using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace FloatFrame
{
    // All Media Foundation objects are created, used and released on the recording thread.
    // Unused COM slots are declared explicitly to match mfobjects.h and mfreadwrite.h.
    internal sealed class Mp4 : IDisposable
    {
        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface MediaType
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64();
            void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
            void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
            void SetItem(); void DeleteItem(); void DeleteAllItems();
            void SetUINT32([In] ref Guid key, int value);
            void SetUINT64([In] ref Guid key, long value);
            void SetDouble();
            void SetGUID([In] ref Guid key, [In] ref Guid value);
        }
        [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Writer
        {
            void AddStream(MediaType type, out int stream);
            void SetInputMediaType(int stream, MediaType type, IntPtr encodingParams);
            void BeginWriting();
            void WriteSample(int stream, Sample sample);
            void SendStreamTick(); void PlaceMarker(); void NotifyEndOfSegment(); void Flush();
            void Finish();
        }
        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Sample
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64();
            void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
            void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem();
            void DeleteItem(); void DeleteAllItems(); void SetUINT32(); void SetUINT64(); void SetDouble(); void SetGUID();
            void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount();
            void GetItemByIndex(); void CopyAllItems(); void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime();
            void SetSampleTime(long time);
            void GetSampleDuration();
            void SetSampleDuration(long duration);
            void GetBufferCount(); void GetBufferByIndex(); void ConvertToContiguousBuffer();
            void AddBuffer(Buffer b);
        }
        [ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Buffer
        {
            void Lock(out IntPtr pixels, IntPtr capacity, IntPtr used);
            void Unlock();
            void GetCurrentLength();
            void SetCurrentLength(int bytes);
        }

        [DllImport("mfplat.dll", PreserveSig=false)] static extern void MFStartup(int version,int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll", PreserveSig=false)] static extern void MFCreateMediaType(out MediaType type);
        [DllImport("mfplat.dll", PreserveSig=false)] static extern void MFCreateMemoryBuffer(int bytes,out Buffer buffer);
        [DllImport("mfplat.dll", PreserveSig=false)] static extern void MFCreateSample(out Sample sample);
        [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode,ExactSpelling=true, PreserveSig=false)]
        static extern void MFCreateSinkWriterFromURL(string url, IntPtr stream, IntPtr attrs, out Writer writer);

        static void Set(MediaType m,string name,int value) { Guid k=new Guid(name); m.SetUINT32(ref k,value); }
        static void Pair(MediaType m,string name,int a,int b) { Guid k=new Guid(name); m.SetUINT64(ref k,((long)a<<32)|(uint)b); }
        static void Type(MediaType m,string name,string value)
        {
            Guid k=new Guid(name), v=new Guid(value+"-0000-0010-8000-00aa00389b71");
            m.SetGUID(ref k, ref v);
        }
        static void Define(MediaType m,string major,string sub)
        {
            Type(m,"48eba18e-f8c9-4687-bf11-0a74c9f96a8f",major);
            Type(m,"f7e34c9a-42e8-4714-b74b-cb29d72c35e5",sub);
        }
        static void VideoFormat(MediaType m,bool encoded,Size size,int fps,int bitrate)
        {
            Define(m,"73646976",encoded?"34363248":"00000016"); // H264 / D3DFMT_X8R8G8B8
            Set(m,"e2724bb8-e676-4806-b4b2-a8d6efb44ccd",2); // progressive
            Pair(m,"1652c33d-d6b2-4012-b834-72030849a37d",size.Width,size.Height);
            Pair(m,"c459a2e8-3d2c-4e44-b132-fee5156c7bb0",fps,1);
            Pair(m,"c6376a1e-8d0a-4027-be45-6d9a0ad39bb6",1,1);
            if (encoded) Set(m,"20332624-fb0d-4d9e-bd0d-cbf6786c102e",bitrate);
        }
        static void AudioFormat(MediaType m,bool encoded)
        {
            Define(m,"73647561",encoded?"00001610":"00000001"); // AAC / PCM
            Set(m,"37e48bf5-645e-4c5b-89de-ada9e29b696a",2);
            Set(m,"5faeeae7-0290-4c31-9e8a-c534f68d9dba",48000);
            Set(m,"f2deb57f-40fa-4764-aa33-ed4f2d1ff669",16);
            Set(m,"1aab75c8-cfef-451c-ab95-ac034b8e1731",encoded?20000:192000);
            if (!encoded) Set(m,"322de230-9eeb-43bd-ab7a-ff412251541d",4);
        }

        Writer writer;
        int video, audio=-1, frameBytes;
        bool initialized, started;
        static void Free(object value) { if (value!=null) Marshal.ReleaseComObject(value); }
        internal Mp4(string file,Size size,int fps,bool withSound)
        {
            frameBytes=checked(size.Width*size.Height*4);
            int bitrate=Native.Clamp((int)((long)size.Width*size.Height*fps/6),1400000,30000000);
            MediaType vIn=null, vOut=null, aIn=null, aOut=null;
            try {
                MFStartup(0x20070,0);
                initialized=true;
                MFCreateSinkWriterFromURL(file,IntPtr.Zero,IntPtr.Zero,out writer);
                MFCreateMediaType(out vOut); VideoFormat(vOut,true,size,fps,bitrate);
                writer.AddStream(vOut,out video);
                if (withSound) {
                    MFCreateMediaType(out aOut); AudioFormat(aOut,true);
                    writer.AddStream(aOut,out audio);
                }
                MFCreateMediaType(out vIn); VideoFormat(vIn,false,size,fps,bitrate);
                writer.SetInputMediaType(video,vIn,IntPtr.Zero);
                if (withSound) {
                    MFCreateMediaType(out aIn); AudioFormat(aIn,false);
                    writer.SetInputMediaType(audio,aIn,IntPtr.Zero);
                }
                writer.BeginWriting();
                started=true;
            } catch { Dispose(); throw; }
            finally { Free(vIn); Free(vOut); Free(aIn); Free(aOut); }
        }
        void Write(int stream,IntPtr src,int length,long at,long duration)
        {
            Buffer b=null; Sample s=null;
            try {
                MFCreateMemoryBuffer(length,out b);
                IntPtr data;
                b.Lock(out data,IntPtr.Zero,IntPtr.Zero);
                try { Native.Copy(data,src,length); } finally { b.Unlock(); }
                b.SetCurrentLength(length);
                MFCreateSample(out s);
                s.AddBuffer(b);
                s.SetSampleTime(at);
                s.SetSampleDuration(duration);
                writer.WriteSample(stream,s);
            } finally { Free(s); Free(b); }
        }
        internal void Frame(IntPtr src,long time,long duration) { Write(video,src,frameBytes,time,duration); }
        internal unsafe void Sound(short[] stereo,int frames,long start)
        {
            long at=start*10000000L/48000;
            fixed (short* p=stereo) Write(audio,(IntPtr)p,frames*4,at,(start+frames)*10000000L/48000-at);
        }
        public void Dispose()
        {
            try {
                if (started) { started=false; writer.Finish(); }
            } finally {
                Free(writer); writer=null;
                if (initialized) { initialized=false; MFShutdown(); }
            }
        }
    }
}
