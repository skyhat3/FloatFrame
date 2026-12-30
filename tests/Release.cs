using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;

namespace FloatFrame
{
    internal static partial class Checks
    {
        static AutomationElement Element(AutomationElement host,string id)
        {
            var search=new PropertyCondition(AutomationElement.AutomationIdProperty,id);
            var timer=Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds<3000) {
                var element=host.FindFirst(TreeScope.Descendants,search);
                if(element!=null && !element.Current.IsOffscreen) return element;
                Thread.Sleep(80);
            }
            throw new Exception("Not visible: "+id);
        }
        static void Activate(AutomationElement host,string id)
        {
            var element=Element(host,id);
            ((InvokePattern)element.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            Thread.Sleep(130);
        }
        static AutomationElement WaitHome(Process p)
        {
            var timer=Stopwatch.StartNew();
            do {
                p.Refresh();
                if (p.HasExited) throw new Exception("App stopped unexpectedly.");
                if (p.MainWindowHandle!=IntPtr.Zero && p.MainWindowTitle.Contains("浮帧")) {
                    var h=AutomationElement.FromHandle(p.MainWindowHandle);
                    if (h!=null && !h.Current.IsOffscreen) return h;
                }
                Thread.Sleep(90);
            } while (timer.ElapsedMilliseconds<7000);
            throw new Exception("App not visible.");
        }
        static void Smoke()
        {
            string path=Path.GetFullPath(Path.Combine(Environment.CurrentDirectory,@"..\..\浮帧.exe"));
            Assert(File.Exists(path),"Built EXE exists");
            if(Process.GetProcessesByName("浮帧").Length!=0) throw new Exception("Already running; refusing to disturb existing session.");
            var prefs=new Prefs();
            for(int i=0;i<prefs.HotKeys.Length;i++) {
                uint key=(uint)(prefs.HotKeys[i]&System.Windows.Forms.Keys.KeyCode);
                bool available=Native.RegisterHotKey(IntPtr.Zero,680+i,Prefs.Modifiers(prefs.HotKeys[i]),key);
                if(available) Native.UnregisterHotKey(IntPtr.Zero,680+i);
                Console.WriteLine("Default hotkey: "+Prefs.Names[i]+" "+prefs.Key((Command)i)+" available="+available);
                Assert(available,"Registered and released "+prefs.Key((Command)i));
            }
            string directory=Path.Combine(Environment.CurrentDirectory,"isolated");
            Directory.CreateDirectory(directory);
            string portable=Path.Combine(directory,"浮帧.exe");
            File.Copy(path,portable,true);
            using(var p=Process.Start(new ProcessStartInfo(portable) { UseShellExecute=false,WorkingDirectory=directory })) {
                try {
                    var root=WaitHome(p);
                    Console.WriteLine("Title: "+root.Current.Name+" | process id "+p.Id);
                    Assert(root.Current.ProcessId==p.Id && Element(root,"Paste").Current.IsEnabled,"Production EXE runs by itself");
                    Assert(root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"Quick"))==null,"No separate quick-pin launcher");
                    var compact=root.Current.BoundingRectangle;
                    Assert(compact.Width/compact.Height>1.8,"Compact production window aspect ratio: "+compact.Width+" x "+compact.Height);
                    Assert(Element(root,"Snip").Current.IsEnabled && Element(root,"Record").Current.IsEnabled,"Selection/record controls enabled");
                    foreach(string id in new[]{"SnipKey","RecKey"}) Console.WriteLine(id+" : "+Element(root,id).Current.Name);
                    Assert(Element(root,"SnipKey").Current.Name=="Ctrl + ~","Production screenshot shortcut is Ctrl + ~");
                    Activate(root,"Settings");
                    Assert(Element(root,"AutoStart").Current.Name=="开机自动启动","Startup toggle is available in General settings");
                    Assert(Element(root,"PreviewToggle").Current.IsEnabled && root.Current.BoundingRectangle.Height>compact.Height,"Settings expands and exposes screenshot preview preference");
                    Activate(root,"MovieTab");
                    Assert(Element(root,"RecMic").Current.IsEnabled,"Recording options visible");
                    Activate(root,"KeysTab"); Assert(Element(root,"SavePrefs").Current.IsEnabled,"Shortcut page accessible");
                    Activate(root,"Discard");
                    Assert(Math.Abs(root.Current.BoundingRectangle.Height-compact.Height)<=1,"Returning to launcher restores compact size");
                    Activate(root,"Hide");
                    p.Refresh(); Assert(!p.HasExited,"Tray close keeps background hotkeys alive");
                    using(var other=Process.Start(new ProcessStartInfo(portable) { UseShellExecute=false, WorkingDirectory=directory })) {
                        Assert(other.WaitForExit(5000) && other.ExitCode==0,"Second start signals running instance");
                    }
                    root=WaitHome(p); Activate(root,"Help"); Activate(root,"ExitApp");
                    Assert(p.WaitForExit(5000) && p.ExitCode==0,"Explicit exit shuts down cleanly");
                } finally {
                    if(!p.HasExited) {
                        try { var root=WaitHome(p); Activate(root,"Help"); Activate(root,"ExitApp"); p.WaitForExit(1200); } catch {}
                    }
                    if(!p.HasExited) { Console.WriteLine("Closing stalled isolated test instance."); p.Kill(); p.WaitForExit(); }
                }
            }
            StartupSmoke(portable,directory);
        }
    }
}
