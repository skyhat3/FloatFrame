using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace FloatFrame
{
    // The current user's Startup shortcut is the source of truth, not a second
    // flag in settings.xml. Merely running the app never adds or repairs it.
    internal sealed class StartupLink
    {
        internal const string Argument="--startup";
        const string Description="浮帧 FloatFrame · 登录后在系统托盘运行";
        const string Name="浮帧 FloatFrame.lnk";
        readonly string folder, executable;
        byte[] original;
        internal string Target { get; private set; }
        internal string Error { get; private set; }
        internal bool Enabled { get { return Target!=null; } }
        internal bool Moved { get { return Enabled && !Same(Target,executable); } }
        internal string FileName { get { return Path.Combine(folder,Name); } }
        internal StartupLink() : this(Environment.GetFolderPath(Environment.SpecialFolder.Startup,
            Environment.SpecialFolderOption.DoNotVerify),Assembly.GetExecutingAssembly().Location) {}
        internal StartupLink(string directory,string program)
        {
            folder=directory;
            executable=Path.GetFullPath(program);
        }
        static bool Same(string a,string b) { return string.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
        static byte[] ReadBytes(string path)
        {
            try {
                if ((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0 ||
                    new FileInfo(path).Length>1024*1024) throw new IOException("同名启动项不可用。");
                return File.ReadAllBytes(path);
            } catch(FileNotFoundException) { return null; }
              catch(DirectoryNotFoundException) { return null; }
        }
        internal void Refresh()
        {
            Target=null; Error=null; original=null;
            try {
                if(string.IsNullOrEmpty(folder) || !Path.IsPathRooted(folder))
                    throw new IOException("无法定位当前用户的启动文件夹。");
                original=ReadBytes(FileName);
                if(original!=null) Target=ReadTarget(FileName);
            } catch(Exception) { Error="无法读取或已有同名启动项。请检查 Windows 启动文件夹。"; }
        }
        static bool Equal(byte[] a,byte[] b) { return a==b || (a!=null && b!=null && a.SequenceEqual(b)); }
        void Replace(byte[] expected,byte[] next)
        {
            string temp=null;
            try {
                if(next!=null) {
                    Directory.CreateDirectory(folder);
                    temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                    using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)) f.Write(next,0,next.Length);
                }
                if(!Equal(expected,ReadBytes(FileName))) throw new IOException("启动项已变化，请重新打开设置。");
                if(next==null) File.Delete(FileName);
                else if(expected==null) File.Move(temp,FileName);
                else File.Replace(temp,FileName,null);
                temp=null;
            } finally { if(temp!=null && File.Exists(temp)) File.Delete(temp); }
        }
        // Change only on explicit Save. On XML failure put back exactly the old link.
        internal void Commit(bool enable,bool relocate,Action save)
        {
            if(enable==Enabled && !(enable && Moved && relocate)) { save(); return; }
            if(Error!=null) throw new IOException(Error);
            byte[] next=enable?Build():null;
            Replace(original,next);
            try { save(); }
            catch {
                try { Replace(next,original); }
                catch { throw new IOException("设置未保存，启动项回退失败。请重新打开设置检查。"); }
                throw;
            }
            original=next; Target=enable?executable:null;
        }
        byte[] Build()
        {
            if(!File.Exists(executable)) throw new IOException("请先将浮帧解压到固定目录。");
            string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".lnk");
            try {
                var link=(ILink)new ShellLink();
                try {
                    link.SetPath(executable);
                    link.SetWorkingDirectory(Path.GetDirectoryName(executable));
                    link.SetArguments(Argument);
                    link.SetDescription(Description);
                    ((IPersistFile)link).Save(temp,true);
                } finally { Marshal.FinalReleaseComObject(link); }
                if(!Same(ReadTarget(temp),executable)) throw new IOException("启动路径不正确，请换用较短的本地路径。");
                return File.ReadAllBytes(temp);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        static string ReadTarget(string path)
        {
            var link=(ILink)new ShellLink();
            try {
                ((IPersistFile)link).Load(path,0);
                var description=new StringBuilder(512);
                var args=new StringBuilder(512);
                var target=new StringBuilder(32768);
                link.GetDescription(description,description.Capacity);
                link.GetArguments(args,args.Capacity);
                // Do not resolve, follow, or execute an existing link.
                link.GetPath(target,target.Capacity,IntPtr.Zero,4);
                if(description.ToString()!=Description || args.ToString()!=Argument ||
                   !Path.IsPathRooted(target.ToString()) || !Same(Path.GetExtension(target.ToString()),".exe"))
                    throw new IOException("不是浮帧创建的启动项。");
                return target.ToString();
            } finally { Marshal.FinalReleaseComObject(link); }
        }

        [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink {}
        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ILink
        {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int length,IntPtr data,uint flags);
            void GetIDList(out IntPtr id);
            void SetIDList(IntPtr id);
            void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int length);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int length);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder args,int length);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int cmd);
            void SetShowCmd(int cmd);
            void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int length,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
            void Resolve(IntPtr hwnd,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }
    }
}
