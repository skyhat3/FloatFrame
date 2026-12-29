using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FloatFrame
{
    // Map each WASAPI packet to the video timeline. Empty loopback intervals become
    // silence rather than shifting later sounds forward. Never open a device by default.
    internal sealed class AudioTimeline
    {
        const int Capacity=48000*4;
        readonly float[] mixed=new float[Capacity*2];
        readonly short[] chunk=new short[960*2];
        internal long Written { get; private set; }

        internal static long ToFrames(long ticks) { return (ticks/10000000)*48000 + (ticks%10000000)*48000/10000000; }
        internal static long Now {
            get {
                long q=Stopwatch.GetTimestamp(),f=Stopwatch.Frequency;
                return (q/f)*10000000+(q%f)*10000000/f;
            }
        }
        internal unsafe void Add(IntPtr data,int count,int hz,int channels,int bits,bool fp,long start,float gain)
        {
            if (count<=0 || data==IntPtr.Zero) return;
            int stride=channels*(bits/8);
            int n=(int)((count*48000L+hz/2)/hz);
            for (int i=0;i<n;i++) {
                long t=start+i;
                if (t<Written || t>=Written+Capacity) continue;
                int k=(int)(t%Capacity)*2;
                double source=(double)i*hz/48000;
                int index=Math.Min(count-1,(int)source);
                int next=Math.Min(count-1,index+1);
                float a=(float)(source-index);
                byte* first=(byte*)data+index*stride;
                byte* last=(byte*)data+next*stride;
                for (int c=0;c<2;c++) {
                    int offset=(channels==1 ? 0:c)*(bits/8);
                    float v=Sample(first+offset,bits,fp)*(1-a)+Sample(last+offset,bits,fp)*a;
                    if (channels>=3) v+=0.58f*Sample(first+2*(bits/8),bits,fp);
                    mixed[k+c]+=v*gain;
                }
            }
        }
        unsafe static float Sample(byte* p,int bits,bool floating)
        {
            if (floating) return *(float*)p;
            if (bits==16) return (*(short*)p)/32768f;
            if (bits==24) return ((int)(sbyte)p[2]*65536+p[1]*256+p[0])/8388608f;
            return (*(int*)p)/2147483648f;
        }
        internal void Write(long ticks,Action<short[],int,long> output)
        {
            long target=ToFrames(ticks);
            while (Written<target) {
                int length=(int)Math.Min(960,target-Written);
                for (int i=0;i<length;i++) {
                    int k=(int)((Written+i)%Capacity)*2;
                    for (int c=0;c<2;c++) {
                        float v=mixed[k+c];
                        chunk[i*2+c]=(short)(Math.Max(-1f, Math.Min(1f,v))*32767f);
                        mixed[k+c]=0;
                    }
                }
                output(chunk,length,Written);
                Written+=length;
            }
        }
        internal void ResetTail() { Array.Clear(mixed,0,mixed.Length); }
    }

    internal sealed class SoundSource : IDisposable
    {
        [ComImport,Guid("bcde0395-e52f-467c-8e3d-c4579291692e")] class Devices {}
        [ComImport,Guid("a95664d2-9614-4f35-a746-de8db63617e6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Enumerator
        {
            void EnumAudioEndpoints();
            void GetDefaultAudioEndpoint(int flow,int role,out Device device);
        }
        [ComImport,Guid("d666063f-1587-4e43-81f1-b948e807363f"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device
        {
            void Activate([In] ref Guid id, uint clsctx, IntPtr parameters, [MarshalAs(UnmanagedType.Interface)] out Client client);
        }
        [ComImport,Guid("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Client
        {
            void Initialize(int shared,uint flags,long duration,long period,IntPtr format,IntPtr session);
            void GetBufferSize(); void GetStreamLatency(); void GetCurrentPadding(); void IsFormatSupported();
            void GetMixFormat(out IntPtr format);
            void GetDevicePeriod(); void Start(); void Stop(); void Reset(); void SetEventHandle();
            void GetService([In] ref Guid id,[MarshalAs(UnmanagedType.Interface)] out Reader reader);
        }
        [ComImport,Guid("c8adbd64-e71e-48a0-a4de-185c395cd317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Reader
        {
            void GetBuffer(out IntPtr p,out int frames,out int flags,out ulong pos,out ulong qpc);
            void ReleaseBuffer(int read);
            void GetNextPacketSize(out int frames);
        }
        Client client;
        Reader reader;
        readonly int rate,channels,bits;
        readonly bool fp;
        bool live;
        long epoch,offset,previousEnd;
        internal SoundSource(bool system)
        {
            Enumerator devices=null; Device device=null;
            IntPtr format=IntPtr.Zero;
            try {
                devices=(Enumerator)new Devices();
                devices.GetDefaultAudioEndpoint(system?0:1,1,out device);
                Guid clientId=typeof(Client).GUID;
                device.Activate(ref clientId,23,IntPtr.Zero,out client);
                client.GetMixFormat(out format);
                int code=(ushort)Marshal.ReadInt16(format);
                channels=Marshal.ReadInt16(format,2);
                rate=Marshal.ReadInt32(format,4);
                bits=Marshal.ReadInt16(format,14);
                if (code==65534 && Marshal.ReadInt16(format,16)>=22) code=Marshal.ReadInt32(format,24);
                fp=code==3;
                if ((fp && bits!=32) || (!fp && (code!=1 || (bits!=16 && bits!=24 && bits!=32))) ||
                    channels<1 || channels>32 || rate<8000 || rate>384000)
                    throw new NotSupportedException("暂不支持此音频设备的格式。");
                client.Initialize(0,system?0x20000u:0u,10000000,0,format,IntPtr.Zero);
                Guid readerId=typeof(Reader).GUID;
                client.GetService(ref readerId,out reader);
            } catch(Exception ex) {
                Dispose();
                throw new InvalidOperationException((system?"系统声音不可用，请检查默认输出设备":"麦克风不可用，请检查默认输入设备与隐私权限")+"，或关闭该音源。",ex);
            } finally {
                if (format!=IntPtr.Zero) Marshal.FreeCoTaskMem(format);
                if (device!=null) Marshal.ReleaseComObject(device);
                if (devices!=null) Marshal.ReleaseComObject(devices);
            }
        }
        internal void Begin(long now,long written)
        {
            epoch=now; offset=written; previousEnd=-1;
            client.Start(); live=true;
        }
        internal void Drain(AudioTimeline track,float gain)
        {
            if (!live) return;
            int n;
            for (int p=0;p<256;p++) {
                reader.GetNextPacketSize(out n);
                if (n<=0) break;
                int frames,flags; ulong device,stamp; IntPtr data;
                reader.GetBuffer(out data,out frames,out flags,out device,out stamp);
                try {
                    int length=(int)((frames*48000L+rate/2)/rate);
                    long now=AudioTimeline.Now;
                    long time=(long)stamp;
                    if ((flags&4)!=0 || time<now-30000000L || time>now+500000L) time=now-(long)frames*10000000L/rate;
                    long index=offset+AudioTimeline.ToFrames(time-epoch);
                    if (previousEnd>=0 && Math.Abs(index-previousEnd)<24) index=previousEnd;
                    if ((flags&2)==0) track.Add(data,frames,rate,channels,bits,fp,index,gain);
                    previousEnd=index+length;
                } finally { reader.ReleaseBuffer(frames); }
            }
        }
        internal void Pause()
        {
            if (!live) return;
            client.Stop(); live=false; client.Reset();
        }
        public void Dispose()
        {
            if (live) { try { Pause(); } catch (COMException) {} }
            if (reader!=null) { Marshal.ReleaseComObject(reader); reader=null; }
            if (client!=null) { Marshal.ReleaseComObject(client); client=null; }
        }
    }
}
