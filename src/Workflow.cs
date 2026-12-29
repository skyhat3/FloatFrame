using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;

namespace FloatFrame
{
    internal sealed partial class Desk
    {
        readonly List<Entry> history=new List<Entry>();
        readonly List<Pin> pins=new List<Pin>();
        bool pending,hidden,scanBusy,firstPin=true;
        int captureVersion;
        bool Locked { get { return pins.Any(p=>p.PassThrough); } }
        Selector selector;
        CountDown countdown;
        Recorder recorder;
        RecordBar bar;
        RecordRim rim;
        bool PanelVisible { get { return home.Window.IsVisible && home.Window.WindowState!=System.Windows.WindowState.Minimized; } }
        void RefreshState() { if(!disposed) home.State(pins.Count,hidden,Locked,recorder!=null); }
        void Add(Entry item)
        {
            history.Insert(0,item);
            long used=history.Sum(x=>x.Bytes);
            while(history.Count>24 || (history.Count>1 && used>192L*1024*1024)) {
                var last=history[history.Count-1]; used-=last.Bytes;
                history.RemoveAt(history.Count-1); Release(last);
            }
            home.SetRecent(history);
        }
        void Release(Entry entry)
        {
            if (preview!=null && preview.Origin==entry && !history.Contains(entry)) Dismiss();
            if (!history.Contains(entry) && !pins.Any(p=>p.Picture==entry)) entry.Image.Dispose();
        }
        void ClearRecent()
        {
            if(history.Any(x=>!x.IsMovie && string.IsNullOrEmpty(x.Saved) && !pins.Any(p=>p.Picture==x))) {
                if (System.Windows.MessageBox.Show(home.Window,"清空后，未保存且没有置顶的截图将无法从浮帧找回。已保存的文件不会删除。","清空最近捕获？",
                    System.Windows.MessageBoxButton.OKCancel,System.Windows.MessageBoxImage.Question,System.Windows.MessageBoxResult.Cancel)!=System.Windows.MessageBoxResult.OK) return;
            }
            var all=history.ToArray(); history.Clear(); home.SetRecent(history);
            foreach(var row in all) Release(row);
        }
        void OnItem(Entry item,string action)
        {
            if(item==null || !history.Contains(item)) return;
            Guard(delegate {
                switch(action) {
                    case "play":
                        if(File.Exists(item.Video)) Process.Start(new ProcessStartInfo(item.Video) { UseShellExecute=true });
                        else Notice("找不到录屏文件","文件可能已被移动或删除",true);
                        break;
                    case "reveal": Pictures.Reveal(cfg.Folder,item.Video??item.Saved); break;
                    case "remove": history.Remove(item); home.SetRecent(history); Release(item); break;
                    case "pin": home.Hide(); Place(item,Native.Mouse,true); break;
                    case "copy": Copy(item,false); break;
                    case "save": SaveAs(item); break;
                    case "scan": Read(item); break;
                    case "pen": Edit(item,null); break;
                }
            });
        }
        void Offer(Entry entry,Rectangle original,string label,string savedPath=null)
        {
            if(disposed || exiting) return;
            if(!cfg.Preview) {
                if(savedPath!=null) Saved(savedPath,false); else Notice(label);
                return;
            }
            Dismiss();
            bool anchored=original.Width>0 && original.Height>0;
            Point center=anchored?new Point(original.Left+original.Width/2,original.Top+original.Height/2):Native.Mouse;
            Action open=savedPath==null?null:new Action(()=>Guard(()=>Pictures.Reveal(cfg.Folder,savedPath)));
            var card=new ShotPreview(entry,label,center,()=>Guard(delegate {
                if(!history.Contains(entry) || pending || selector!=null || exiting) return;
                Place(entry,anchored?original.Location:center,!anchored);
            }),open);
            preview=card;
            card.FormClosed+=delegate { if (preview==card) preview=null; };
            card.Show();
        }
        void Copy(Entry entry,bool offer,Rectangle original=default(Rectangle))
        {
            try { copyPicture(entry.Image); }
            catch(Exception ex) {
                if(offer && cfg.Preview) Offer(entry,original,"复制失败");
                else Notice("剪贴板正忙，图片仍在浮帧中",ex.Message,true,home.Show);
                return;
            }
            if (offer) Offer(entry,original,"截图已复制"); else Notice("图片已复制");
        }
        void SaveAs(Entry item,Rectangle? original=null)
        {
            string path=Pictures.ChoosePath(cfg.Folder);
            if(path==null) return;
            Pictures.SavePng(item.Image,path,true); item.Saved=path;
            if(original.HasValue) Offer(item,original.Value,"截图已保存",path);
            else Saved(path,false);
        }
        void Saved(string path,bool movie)
        {
            Notice(movie?"录屏已保存":"截图已保存",Path.GetFileName(path)+"  ·  点击查看文件",false,()=>Pictures.Reveal(cfg.Folder,path));
        }
        async void Read(Entry item)
        {
            if (scanBusy) { Notice("正在提取文字，请稍候"); return; }
            scanBusy=true;
            try {
                Notice("正在本机提取文字…");
                string result;
                using(var snapshot=(Bitmap)item.Image.Clone()) result=await Task.Run(()=>TextScan.Read(snapshot));
                Post(delegate {
                    Dismiss();
                    if (string.IsNullOrWhiteSpace(result)) Notice("没有识别到文字","试试框选更清晰的文字区域",true);
                    else home.Read(result);
                });
            } catch(Exception ex) { Post(()=>Notice("文字识别未完成",ex.Message,true)); }
            finally { scanBusy=false; }
        }
        void Import(string[] paths)
        {
            if(pending || selector!=null || exiting) return;
            Point p=Native.Mouse; int done=0,errors=0;
            foreach(var path in paths) {
                try {
                    var row=new Entry(Pictures.Open(path));
                    Add(row); p.Offset(done>0?22:0,done>0?22:0);
                    Place(row,p,true); done++;
                } catch { errors++; }
            }
            if(done!=0) home.Hide();
            if(errors!=0) Notice("未能打开 "+errors+" 张图片","请检查图片格式与大小",true);
        }
        void Paste()
        {
            Guard(delegate {
                var image=Pictures.Paste();
                if(image==null) { Notice("剪贴板里没有图片","先复制图片，或把图片文件拖到主面板"); return; }
                var row=new Entry(image); Add(row); home.Hide(); Place(row,Native.Mouse,true);
            });
        }
        void Place(Entry item,Point location,bool center)
        {
            if(hidden) TogglePins();
            var pin=new Pin(item,location,center);
            pins.Add(pin);
            pin.Requested=HandlePin;
            pin.FormClosed+=delegate {
                pins.Remove(pin); Release(pin.Picture);
                if(pins.Count==0) hidden=false;
                RefreshState();
            };
            pin.Show(); pin.Activate();
            RefreshState();
            if (firstPin) {
                firstPin=false;
                Notice("已置顶贴图","滚轮缩放  ·  Ctrl + 滚轮调透明度  ·  右键更多操作");
            }
        }
        void HandlePin(Pin pin,string op)
        {
            if (pending || selector!=null || exiting) return;
            Guard(delegate {
                switch(op) {
                    case "home": home.Show(); break;
                    case "copy": Copy(pin.Picture,false); break;
                    case "save": SaveAs(pin.Picture); break;
                    case "scan": Read(pin.Picture); break;
                    case "pen": Edit(pin.Picture,pin); break;
                    case "joinv": case "joinh": JoinPins(op=="joinv"); break;
                    case "rotate":
                        var copy=(Bitmap)pin.Picture.Image.Clone();
                        copy.RotateFlip(RotateFlipType.Rotate90FlipNone);
                        var row=new Entry(copy); var prior=pin.Picture;
                        Add(row); pin.Replace(row); Release(prior); break;
                    case "through":
                        RefreshState();
                        Notice("已开启鼠标穿透","点击恢复交互，也可从主面板或托盘恢复",false,TogglePins); break;
                }
            });
        }
        void TogglePins()
        {
            if (pins.Count==0) { Notice("还没有置顶的截图","点击截图 · "+cfg.Key(Command.Snip),false,()=>CommandFor("snip")); return; }
            if(Locked) {
                foreach(var p in pins.Where(a=>a.PassThrough)) p.SetPassThrough(false);
                hidden=false;
            } else hidden=!hidden;
            foreach(var p in pins) {
                if (hidden) p.Hide();
                else { if (!p.Visible) p.Show(); p.TopMost=true; p.BringToFront(); }
            }
            RefreshState();
        }
        void JoinPins(bool vertical)
        {
            var ordered=vertical ? pins.OrderBy(p=>p.Top).ThenBy(p=>p.Left):pins.OrderBy(p=>p.Left).ThenBy(p=>p.Top);
            var result=Pictures.Join(ordered.Select(p=>p.Picture.Image).ToList(),vertical);
            Accept(new CaptureResult { Action=Use.Copy,Image=result },null);
        }
        void Prepare()
        {
            captureVersion++;
            pending=true;
            Dismiss(); home.Hide();
            foreach(var p in pins) p.DismissShelf();
        }
        bool Ready()
        {
            if(recorder!=null) { Notice("录屏进行中","请先停止录制，再开始截取或编辑",true); return false; }
            return !pending && selector==null && !exiting;
        }
        void Edit(Entry item,Pin pin)
        {
            if(!Ready()) return;
            bool restore=PanelVisible;
            Prepare();
            Rectangle screen=pin==null?Screen.FromPoint(Native.Mouse).Bounds:Screen.FromControl(pin).Bounds;
            if (pin!=null) pin.Hide();
            try { ShowSelector((Bitmap)item.Image.Clone(),screen,Mode.Edit,restore,pin,null); }
            catch { Cancel(restore,pin); throw; }
        }
        void Cancel(bool restore,Pin pin)
        {
            pending=false;
            if (exiting) return;
            if (pin!=null && !pin.IsDisposed && !hidden) pin.Show();
            if (restore) home.Show();
        }
        void Count(int seconds,string label,Point center,Action next,Action cancel)
        {
            int version=captureVersion;
            var dialog=new CountDown(seconds,label,center);
            countdown=dialog;
            dialog.FormClosed+=delegate {
                countdown=null;
                Post(()=>{ if (dialog.Completed && version==captureVersion) Later(120,next); else cancel(); });
            };
            dialog.Show();
        }
        void Capture(Mode mode,int delay=0,bool full=false,bool instant=false)
        {
            if(!Ready()) return;
            bool restore=PanelVisible;
            Rectangle active=Screen.FromPoint(Native.Mouse).Bounds;
            Prepare();
            Action take=delegate {
                try {
                    Native.DwmFlush();
                    if (full) {
                        if(mode==Mode.Video) {
                            var spec=new RecordingOptions { Area=active,Cursor=cfg.Cursor,Directory=cfg.Folder,Fps=cfg.Fps,
                                MaxEdge=cfg.MaxEdge,Microphone=cfg.Mic,SystemSound=cfg.SystemSound };
                            PrepareVideo(spec,cfg.Countdown,restore);
                        } else {
                            pending=false;
                            Accept(new CaptureResult { Action=instant?Use.Pin:Use.Copy,Image=Native.Capture(active),Region=active },null);
                        }
                    } else {
                        var bounds=screenBounds();
                        var candidates=Native.Windows(bounds);
                        var shot=Native.Capture(bounds);
                        ShowSelector(shot,bounds,mode,restore,null,candidates,instant);
                    }
                } catch { Cancel(restore,null); throw; }
            };
            if(delay>0) Count(delay,"即将开始截图",Native.Mouse,take,()=>Cancel(restore,null));
            else Later(160,take);
        }
        void ShowSelector(Bitmap picture,Rectangle area,Mode mode,bool restore,Pin pin,List<Rectangle> candidates,bool instant=false)
        {
            int version=captureVersion;
            Selector window=null;
            try {
                window=new Selector(picture,area,mode,cfg,candidates,instant);
                selector=window;
                window.FormClosed+=delegate {
                    var result=window.Result;
                    bool useCount=window.Countdown;
                    selector=null;
                    if (exiting) { if (result!=null && result.Image!=null) result.Image.Dispose(); return; }
                    Post(delegate {
                        if (version!=captureVersion) {
                            if (result!=null && result.Image!=null) result.Image.Dispose();
                            Cancel(false,pin); return;
                        }
                        if (result==null) { Cancel(restore,pin); return; }
                        if (result.Action==Use.Record) { PrepareVideo(result.Video,useCount,restore); return; }
                        pending=false;
                        if(pin!=null && !pin.IsDisposed && !hidden) pin.Show();
                        Accept(result,pin);
                        if(restore && mode==Mode.Edit && pin==null && result.Action!=Use.Pin) home.Show();
                    });
                };
                window.Show();
            } catch {
                selector=null;
                if(window!=null) window.Dispose(); else picture.Dispose();
                throw;
            }
        }
        void Accept(CaptureResult result,Pin edited)
        {
            if (result.Action==Use.Color) { Pictures.CopyText(result.Text); Notice("已复制色值  "+result.Text); return; }
            var entry=new Entry(result.Image);
            Add(entry);
            string warning=null;
            if (cfg.AutoSave && result.Action!=Use.Save) {
                try { entry.Saved=Pictures.SaveAuto(entry.Image,cfg.Folder); }
                catch(Exception ex) { warning="自动保存失败："+ex.Message; }
            }
            switch(result.Action) {
                case Use.Copy: Copy(entry,true,result.Region); break;
                case Use.Pin:
                    if(cfg.PinCopy) {
                        try { copyPicture(entry.Image); }
                        catch { warning="剪贴板正忙，可在贴图上按 Ctrl + C 重试。"; }
                    }
                    Place(entry,result.Region.Location,false); break;
                case Use.Save: SaveAs(entry,result.Region); break;
                case Use.Text: Read(entry); break;
                case Use.Replace:
                    if (edited!=null && !edited.IsDisposed) {
                        var old=edited.Picture; edited.Replace(entry); Release(old);
                        if(cfg.PinCopy) {
                            try { copyPicture(entry.Image); }
                            catch { warning="剪贴板正忙，可在贴图上按 Ctrl + C 重试。"; }
                        }
                        Notice("已更新贴图");
                    } else { Copy(entry,true); }
                    break;
            }
            if(warning!=null) Notice("截图已保留在最近捕获",warning,true,home.Show);
        }
        void PrepareVideo(RecordingOptions options,bool useCount,bool restore)
        {
            pending=true;
            Action begin=delegate {
                pending=false;
                if (exiting) return;
                try {
                    var rec=new Recorder(options);
                    if(!Screen.AllScreens.Any(s=>s.Bounds==options.Area) &&
                       options.Area.Width<=SystemInformation.MaxWindowTrackSize.Width-8 &&
                       options.Area.Height<=SystemInformation.MaxWindowTrackSize.Height-8) {
                        rim=new RecordRim(options.Area);
                        rim.Show();
                    }
                    bar=new RecordBar(rec,options,cfg);
                    bar.Show();
                    Native.DwmFlush();
                    recorder=rec;
                    rec.Start();
                    monitor.Start();
                    RefreshState();
                } catch {
                    if(bar!=null) {bar.Dispose();bar=null;}
                    if(rim!=null) {rim.Dispose();rim=null;}
                    recorder=null; Cancel(restore,null); throw;
                }
            };
            if(useCount) Count(3,"即将开始录屏",new Point(options.Area.Left+options.Area.Width/2,options.Area.Top+options.Area.Height/2),
                begin,()=>Cancel(restore,null));
            else Later(150,begin);
        }
        void StopVideo()
        {
            if (recorder==null) return;
            if (bar!=null && !bar.IsDisposed) bar.Finish(); else recorder.Stop();
        }
        void Observe()
        {
            var task=recorder;
            if (task==null) { monitor.Stop(); return; }
            RecorderState state=task.State;
            if (bar!=null && !bar.IsDisposed) bar.Invalidate();
            if (rim!=null && !rim.IsDisposed) rim.Paused(state==RecorderState.Paused);
            if (state!=RecorderState.Done && state!=RecorderState.Error) {
                string text=(state==RecorderState.Paused?"浮帧 · 已暂停  ":"浮帧 · 录制中  ")+Recorder.Display(task.Duration);
                if (tray.Text!=text) tray.Text=text;
                return;
            }
            monitor.Stop();
            if (bar!=null) { bar.Close(); bar=null; }
            if (rim!=null) { rim.Close(); rim=null; }
            recorder=null; tray.Text="浮帧 · 截图与录屏"; RefreshState();
            if (task.Failure!=null) {
                exitWhenDone=false;
                if (task.Preview!=null) task.Preview.Dispose();
                if (File.Exists(task.TempPath))
                    Notice("录制中断，点击检查临时文件",task.Failure,true,()=>Pictures.Reveal(cfg.Folder,task.TempPath));
                else Notice("录屏未完成",task.Failure,true,()=>{home.Show();home.Configure(1);});
            } else if (task.FinalPath!=null) {
                if(task.Preview!=null) Add(new Entry(task.Preview,task.FinalPath,Recorder.Display(task.Duration)));
                Saved(task.FinalPath,true);
            }
            if(exitWhenDone) Shutdown();
        }
    }
}
