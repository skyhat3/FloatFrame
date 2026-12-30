using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace FloatFrame
{
    internal static partial class Checks
    {
        static void StartupTests()
        {
            // Never write to the actual Windows Startup folder.
            var dir=Path.Combine(Environment.CurrentDirectory,"启动 测试",Guid.NewGuid().ToString("N"));
            var exe=typeof(Checks).Assembly.Location;
            var store=new StartupLink(dir,exe);
            var ui=new Dashboard(new Prefs(),null) { Startup=store };
            ui.Save=p=>{ui.CommitSettings(()=>p.Save(Path.Combine(dir,"prefs.xml"))); return true;};
            var box=ui.Find<CheckBox>("AutoStart");
            Action<string> click=id=>ui.Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            try {
                ui.Configure(0);
                Assert(!Directory.Exists(dir) && box.IsChecked==false,"Opening settings creates no startup files");
                box.IsChecked=true;
                Assert(!File.Exists(store.FileName),"Toggle is pending until Save");
                click("SavePrefs");
                var original=File.ReadAllBytes(store.FileName);
                ui.Configure(0);
                Assert(box.IsChecked==true && store.Target==exe && !store.Moved,"Save writes a real Shell Link and settings reload its target/argument");
                click("Reset");
                Assert(box.IsChecked==false && File.Exists(store.FileName),"Reset can still be cancelled");
                click("Discard");
                ui.Configure(0);
                Assert(box.IsChecked==true,"Cancel preserves enabled startup");
                box.IsChecked=false;
                bool failed=false;
                try { ui.CommitSettings(()=>{ throw new IOException("Test failed settings write"); }); }
                catch(IOException) { failed=true; }
                Assert(failed && File.ReadAllBytes(store.FileName).SequenceEqual(original),"Failed XML write restores exact shortcut bytes");
                string moved=Path.Combine(dir,"另一个 位置.exe");
                File.Copy(exe,moved);
                ui.Startup=new StartupLink(dir,moved);
                ui.Configure(0);
                Assert(ui.Startup.Moved && ui.Btn("Relocate").Visibility==Visibility.Visible,"Portable move detected");
                click("SavePrefs");
                Assert(File.ReadAllBytes(store.FileName).SequenceEqual(original),"Unrelated save never takes over another copy");
                ui.Configure(0); click("Relocate"); click("SavePrefs"); ui.Configure(0);
                Assert(!ui.Startup.Moved && ui.Startup.Target==moved,"Explicit update rebinds an EXE path containing spaces and Unicode");
                box.IsChecked=false; click("SavePrefs");
                Assert(!File.Exists(store.FileName),"Turning off removes the managed shortcut");
                ui.Configure(0); box.IsChecked=true;
                failed=false;
                try { ui.CommitSettings(()=>{throw new IOException("Test");}); } catch(IOException) { failed=true; }
                Assert(failed && !File.Exists(store.FileName),"Failed settings cannot leave startup enabled");
                File.WriteAllText(store.FileName,"external");
                failed=false;
                try { ui.CommitSettings(()=>{}); } catch(IOException) { failed=true; }
                Assert(failed && File.ReadAllText(store.FileName)=="external","Concurrent change is not overwritten");
                ui.Configure(0); click("Reset"); click("SavePrefs");
                Assert(!box.IsEnabled && File.ReadAllText(store.FileName)=="external","Non-owned file survives reset and save");
                File.Delete(store.FileName);
                ui.Configure(0); box.IsChecked=true; click("SavePrefs");
                ui.Configure(0); click("Reset"); click("SavePrefs");
                Assert(!File.Exists(store.FileName),"Reset plus Save removes the managed link");
                File.Delete(moved);
            } finally { ui.Closing=true; ui.Window.Close(); }
        }

        static void StartupSmoke(string executable,string directory)
        {
            string folder=Path.Combine(directory,"启动 模拟",Guid.NewGuid().ToString("N"));
            var link=new StartupLink(folder,executable);
            link.Refresh();
            link.Commit(true,false,()=>{});
            try {
                link.Refresh();
                Assert(link.Target==executable,"Isolated shortcut targets the tested portable application");
                using(var p=Process.Start(new ProcessStartInfo(link.FileName) {UseShellExecute=true})) {
                    Assert(p!=null,"Windows Shell launched isolated shortcut");
                    try {
                        p.WaitForInputIdle(5000);
                        Thread.Sleep(900); p.Refresh();
                        Assert(!p.HasExited && p.MainWindowHandle==IntPtr.Zero,"Startup launches with no visible main window");
                        using(var other=Process.Start(new ProcessStartInfo(executable,StartupLink.Argument) {UseShellExecute=false}))
                            Assert(other.WaitForExit(5000) && other.ExitCode==0,"Duplicate startup exits normally");
                        Thread.Sleep(450); p.Refresh();
                        Assert(p.MainWindowHandle==IntPtr.Zero,"Duplicate startup does not pop the dashboard");
                        using(var other=Process.Start(new ProcessStartInfo(executable) {UseShellExecute=false}))
                            Assert(other.WaitForExit(5000) && other.ExitCode==0,"Manual launch signals the tray instance");
                        var root=WaitHome(p);
                        Assert(root.Current.ProcessId==p.Id && Element(root,"Snip").Current.IsEnabled,"Normal launch restores the same dashboard");
                        Activate(root,"Help"); Activate(root,"ExitApp");
                        Assert(p.WaitForExit(5000) && p.ExitCode==0,"Tray-started instance exits cleanly");
                    } finally {
                        if(!p.HasExited && p.MainModule.FileName==executable) { p.Kill(); p.WaitForExit(); }
                    }
                }
            } finally { link.Refresh(); if(link.Target==executable) link.Commit(false,false,()=>{}); }
            Assert(!File.Exists(link.FileName),"Isolated startup test cleaned up");
        }
    }
}
