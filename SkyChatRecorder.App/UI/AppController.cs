using System.Diagnostics;
using System.Windows.Interop;
using SkyChatRecorder.Core.Models;
using CaptureMode=SkyChatRecorder.Core.Models.CaptureMode;
using SkyChatRecorder.Core.Native;
using SkyChatRecorder.Core.Services;
using Drawing=System.Drawing;
namespace SkyChatRecorder.UI;
public sealed class AppController:IDisposable
{
    private readonly DataRootService root;
    private readonly ConfigService configs;
    private readonly LoggerService log;
    private readonly MessageWindow message;
    private readonly HotkeyService hotkeys;
    private readonly ClipboardService clipboard;
    private readonly VisionQueue vision;
    private readonly Dictionary<string,(TimelineRow Row,DispatcherTimer Timer)> edits=new();
    private MainWindow? main;
    private FloatingDockWindow? dock;
    private TrayService? tray;
    private ToastOverlay? toast;
    private bool floating,exiting,exitInProgress,captureBusy,captureCanceled,sessionDeleting;
    private TaskCompletionSource<CaptureRegion?>? selecting;
    public AppConfig Config=>configs.Config;
    public SessionService Sessions{get;}
    public SessionViewModel View{get;}
    public string Status=>hotkeys.Status+" · "+(Config.Clipboard.AutoWatchEnabled?"监听开":"监听关")+" · 识图队列 "+vision.Count;
    public int VisionQueueCount=>vision.Count;
    public bool Exiting=>exiting;
    public bool ExitInProgress=>exitInProgress;
    public bool SessionDeleting=>sessionDeleting;
    public bool VisionReady=>vision.Ready;
    public event Action? StatusChanged;
    public AppController(DataRootService root)
    {
        this.root=root;configs=new(root.Root);log=new(root.Root);Sessions=new(root.Root);View=new(Sessions);
        message=new(root.InstanceName);hotkeys=new(message);vision=new(Sessions);
        clipboard=new(message,()=>Config.Clipboard,()=>sessionDeleting?null:View.SessionId,async (sid,text,at,speaker)=>{await Sessions.AddTextAsync(sid,text,EntrySource.Clipboard,at,speaker);},Toast);
        message.Hotkey+=OnHotkey;message.DisplayChange+=()=>{captureCanceled=true;selecting?.TrySetResult(null);};
        message.ShowRequested+=ShowCurrent;
        Sessions.Changed+=id=>Application.Current.Dispatcher.BeginInvoke(new Action(async ()=>{try{if(id==View.SessionId)await View.RefreshAsync();}catch{Toast("时间轴刷新失败");}}));
        Sessions.SaveState+=(id,status)=>Application.Current.Dispatcher.BeginInvoke(new Action(()=>View.SetSaveStatus(id,status)));
        vision.Changed+=()=>Application.Current.Dispatcher.BeginInvoke(new Action(NotifyStatus));
    }
    public async Task StartAsync()
    {
        await Sessions.InitializeAsync();var list=await Sessions.ListAsync();
        string? id=list.FirstOrDefault(s=>s.Id==Config.Ui.LastSessionId)?.Id??list.FirstOrDefault()?.Id;
        if(id==null)id=await Sessions.NewAsync();
        await View.SwitchAsync(id);Config.Ui.LastSessionId=id;
        hotkeys.Apply(Config.Hotkeys,true);
        // Require a deliberate action each run to resume automatic clipboard recording.
        Config.Clipboard.AutoWatchEnabled=false;clipboard.UpdateListener();
        ConfigureVision();
        UiHelpers.ApplyTheme(Config.Ui.Theme);
        main=new MainWindow(this);dock=new FloatingDockWindow(this);tray=new TrayService(this);
        Application.Current.MainWindow=main;main.Show();NotifyStatus();
        if(configs.RecoveryNotice!=null)Toast(configs.RecoveryNotice);
        if(Sessions.RecoveryNotices.Count>0)MessageBox.Show(string.Join("\n",Sessions.RecoveryNotices),"会话恢复",MessageBoxButton.OK,MessageBoxImage.Information);
        log.Event("startup");
    }
    private void ConfigureVision(){string key="";try{key=ConfigService.Decrypt(Config.Llm.ApiKeyEncrypted);}catch{log.Event("key_decryption_failed");}vision.Configure(Config.Llm,key);}
    public void NotifyStatus(){StatusChanged?.Invoke();}
    public void Toast(string text)
    {
        if(exiting)return;
        try{toast?.Close();toast=new ToastOverlay(text);toast.Closed+=(_,_)=>toast=null;toast.Show();}catch{}
    }
    private async void OnHotkey(int id)
    {
        try
        {
            if(exiting||exitInProgress||sessionDeleting)return;
            switch(id){case 1:await clipboard.CaptureAsync();break;case 2:await CaptureAsync(Config.Capture.AutoOcrOnScreenshot);break;case 3:await CaptureAsync(true);break;case 4:ToggleLock();break;case 5:{bool desired=!Config.Clipboard.AutoWatchEnabled;SetWatch(desired);if(Config.Clipboard.AutoWatchEnabled==desired)Toast(desired?"剪贴板自动监听已开启":"剪贴板自动监听已暂停");break;}}
        }catch{Toast("操作失败，请检查设置或存储目录");log.Event("hotkey_action_failed");}
    }
    private void SaveConfig()
    {
        try{configs.Save(Config);}catch{Toast("配置保存失败");log.Event("config_save_failed");}
        NotifyStatus();
    }
    public bool ApplySettings(AppConfig next)
    {
        var old=Config;bool hotkeyChanged=!next.Hotkeys.Values().SequenceEqual(old.Hotkeys.Values());
        if(hotkeyChanged&&!hotkeys.Apply(next.Hotkeys)){NotifyStatus();return false;}
        try{configs.Save(next);}
        catch{if(hotkeyChanged)hotkeys.Apply(old.Hotkeys);Toast("配置写入失败");return false;}
        if(!clipboard.UpdateListener()){Config.Clipboard.AutoWatchEnabled=false;SaveConfig();Toast("剪贴板监听注册失败");}
        ConfigureVision();UiHelpers.ApplyTheme(Config.Ui.Theme);dock?.ApplyConfig();NotifyStatus();return true;
    }
    public string HotkeyStatus=>hotkeys.Status;
    public AppConfig CopyConfig()=>configs.Copy();
    public void Settings()
    {
        var w=new SettingsWindow(this){Owner=main?.IsVisible==true?main:dock?.IsVisible==true&&dock.Locked==false?dock:null};w.ShowDialog();
        NotifyStatus();
    }
    public void SetWatch(bool value){if(Config.Clipboard.AutoWatchEnabled==value)return;Config.Clipboard.AutoWatchEnabled=value;if(!clipboard.UpdateListener()){Config.Clipboard.AutoWatchEnabled=false;Toast("监听失败");}SaveConfig();}
    public void SetMode(CaptureMode mode){Config.Capture.Mode=mode;SaveConfig();}
    public void SetAutoOcr(bool value){Config.Capture.AutoOcrOnScreenshot=value;SaveConfig();}
    public void SetOpacity(double value){Config.Ui.FloatingOpacity=Math.Clamp(value,.3,1);dock?.ApplyOpacity();SaveConfig();}
    public void SetTheme(string theme){var norm=UiHelpers.NormalizeTheme(theme);Config.Ui.Theme=norm;UiHelpers.ApplyTheme(norm);SaveConfig();}
    public void ToggleTheme()=>SetTheme(UiHelpers.IsDarkTheme?"Light":"Dark");
    public void SaveDockGeometry(double left,double top,double width,double height)
    {if(!double.IsFinite(left)||!double.IsFinite(top)||!double.IsFinite(width)||!double.IsFinite(height))return;Config.Ui.FloatingLeft=left;Config.Ui.FloatingTop=top;Config.Ui.FloatingWidth=width;Config.Ui.FloatingHeight=height;SaveConfig();}
    // Hide both surfaces without changing the active presentation mode, listener,
    // hotkeys, OCR queue, session or application lifetime.
    public void MinimizeToTray()
    {
        if(exiting||exitInProgress)return;
        main?.Hide();dock?.Hide();
    }
    public void ShowCurrent(){if(floating){dock?.Show();if(dock?.Locked==false)dock.Activate();}else{main?.Show();if(main!=null){main.WindowState=WindowState.Normal;main.Activate();}}}
    public void ShowMain(){floating=false;dock?.Hide();main?.Show();if(main!=null){main.WindowState=WindowState.Normal;main.Activate();}}
    public void ShowDock(){floating=true;main?.Hide();dock?.Show();if(dock?.Locked==false)dock.Activate();}
    public void ToggleLock(){if(dock==null)return;dock.SetLocked(!dock.Locked);if(!dock.IsVisible)Toast(dock.Locked?"窄浮窗已锁定穿透":"窄浮窗已解锁");NotifyStatus();}
    public void Unlock(){dock?.SetLocked(false);NotifyStatus();}
    public async Task SwitchAsync(string id)
    {
        if(sessionDeleting||id==View.SessionId)return;await FlushEditsAsync();if(sessionDeleting)return;clipboard.ResetShiftContext();await View.SwitchAsync(id);Config.Ui.LastSessionId=id;SaveConfig();
    }
    public async Task NewAsync(){if(sessionDeleting)return;await FlushEditsAsync();if(sessionDeleting)return;var id=await Sessions.NewAsync();await SwitchAsync(id);}
    public async Task DeleteSessionAsync(SessionInfo target)
    {
        if(sessionDeleting||exiting)return;
        var confirm=$"确定删除 {target.CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm} 的会话及其中全部聊天记录吗？\n\n此操作不可撤销，原始截图和已导出的文件不会删除。";
        var answer=main?.IsVisible==true
            ?MessageBox.Show(main,confirm,"删除会话",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)
            :MessageBox.Show(confirm,"删除会话",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No);
        if(answer!=MessageBoxResult.Yes||sessionDeleting||exiting)return;
        sessionDeleting=true;NotifyStatus();
        try
        {
            await FlushEditsAsync();
            clipboard.ResetShiftContext();
            if(target.Id==View.SessionId&&captureBusy){captureCanceled=true;selecting?.TrySetResult(null);}
            var result=await Sessions.DeleteSessionAsync(target.Id);
            if(!result.Deleted){await View.RefreshAsync();Toast("会话已不存在");return;}
            // Cancel only tasks belonging to the deleted ID. Its durable marker already
            // fences all late writes, including any task enqueued after this cancellation.
            await vision.CancelSessionAsync(target.Id);
            if(View.SessionId==target.Id)
            {
                await View.SwitchAsync(result.ReplacementSessionId!);
                Config.Ui.LastSessionId=result.ReplacementSessionId;SaveConfig();
            }
            else await View.RefreshAsync();
            Toast(result.CleanupPending?"会话已删除，残留文件将在下次启动时重试清理":"会话已删除");
        }
        catch{Toast("会话删除或刷新失败，请检查数据目录");log.Event("session_delete_failed");}
        finally{sessionDeleting=false;clipboard.ResetShiftContext();NotifyStatus();}
    }
    public async Task ManualAsync(string text){if(View.SessionId is string id)await Sessions.AddTextAsync(id,text,EntrySource.Manual);}
    public Task CopyAsync(string text)=>clipboard.SetTextInternal(text);
    public async Task CopyEntriesAsync(IEnumerable<ChatEntry>? selected=null)
    {
        await FlushEditsAsync();if(View.SessionId is not string id)return;var snapshot=await Sessions.SnapshotAsync(id);
        var ids=selected?.Select(e=>e.Id).ToHashSet();
        var entries=ids==null?snapshot.Entries:snapshot.Entries.Where(e=>ids.Contains(e.Id)).ToList();
        var text=SessionService.Export(entries,false,Config.Ui.ShowSpeakerTags);if(text.Length>0)await CopyAsync(text);
    }
    public void ScheduleEdit(TimelineRow row)
    {
        if(!row.HasDraft||row.Entry==null||row.Entry.Status!=EntryStatus.Done)return;
        string id=row.Entry.Id;if(edits.TryGetValue(id,out var old))old.Timer.Stop();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};timer.Tick+=async (_,_)=>{timer.Stop();await CommitEditAsync(row);};edits[id]=(row,timer);timer.Start();
    }
    public async Task CommitEditAsync(TimelineRow row)
    {
        if(row.Entry==null||!row.HasDraft)return;var e=row.Entry;var text=row.EditText;
        if(edits.Remove(e.Id,out var t))t.Timer.Stop();
        await Sessions.EditAsync(e.SessionId,e.Id,text:text);
        if(row.EditText==text)row.HasDraft=false;
    }
    public async Task FlushEditsAsync(){foreach(var p in edits.Values.ToArray()){p.Timer.Stop();await CommitEditAsync(p.Row);}}
    public async Task<SpeakerBatchResult?> AssignSpeakersAsync(string sessionId,IEnumerable<string> selectedIds,SpeakerChoice choice)
    {
        var ids=selectedIds.Distinct(StringComparer.Ordinal).ToArray();
        if(ids.Length==0||sessionDeleting||exiting||View.SessionId!=sessionId)return null;
        await FlushEditsAsync();
        if(sessionDeleting||exiting||View.SessionId!=sessionId){Toast("会话已切换，未修改记录");return null;}
        var result=await Sessions.SetSpeakersAsync(sessionId,ids,choice);
        if(View.SessionId==sessionId)await View.RefreshAsync();
        if(!result.Saved)Toast("标注尚未可靠保存，请点击重试保存");
        else if(result.Updated>0)Toast($"已将 {result.Updated} 条标注为「{choice.Label}」"+(result.Matched<result.Requested?$" · {result.Requested-result.Matched} 条已不存在或不可编辑":""));
        else Toast("所选记录无需修改或已不存在");
        return result;
    }

    public async Task ManageSpeakersAsync()
    {
        if(sessionDeleting||exiting||View.SessionId is not string id)return;
        await FlushEditsAsync();
        if(View.SessionId!=id||sessionDeleting)return;
        var snap=await Sessions.TrySnapshotAsync(id);
        if(snap==null||View.SessionId!=id)return;
        var window=new SpeakerManagerWindow(this,id,snap.CustomSpeakers)
        {
            Owner=main?.IsVisible==true?main:dock?.IsVisible==true&&dock.Locked==false?dock:null
        };
        window.ShowDialog();
        if(View.SessionId==id)await View.RefreshAsync();
    }

    public async Task EntryActionAsync(TimelineRow row,string action)
    {
        if(action=="group"){await View.ToggleGroupAsync(row);return;}
        var e=row.Entry;if(e==null)return;
        await CommitEditAsync(row);
        switch(action)
        {
            case "speaker":
                var options=View.SpeakerOptions.ToArray();
                int index=Array.FindIndex(options,option=>option.Matches(e));
                await AssignSpeakersAsync(e.SessionId,new[]{e.Id},options[(index+1)%options.Length]);break;
            case "restore":await Sessions.EditAsync(e.SessionId,e.Id,restore:true);break;
            case "copy":await CopyEntriesAsync(new[]{e});break;
            case "image":if(e.ImagePath!=null&&File.Exists(e.ImagePath))Open(e.ImagePath);else Toast("原图已移动或不存在");break;
            case "delete":await vision.CancelBatchAsync(e.SessionId,e.BatchId);await Sessions.DeleteAsync(e.SessionId,e.Id);break;
            case "cancel":await vision.CancelBatchAsync(e.SessionId,e.BatchId);break;
            case "retry":case "full":
                if(!vision.Ready){Toast("请先配置并授权云端识图");return;}
                try{await vision.CancelBatchAsync(e.SessionId,e.BatchId);var t=await Sessions.RetryAsync(e.SessionId,e.Id,action=="full");if(t!=null)_=vision.EnqueueAsync(t);}
                catch{Toast("原图已移动、删除或修改，无法重试");}break;
        }
    }
    public async Task ExportAsync(bool markdown)
    {
        await FlushEditsAsync();if(View.SessionId is not string id)return;
        try
        {
            var snapshot=await Sessions.SnapshotAsync(id);var dir=Config.Capture.ExportDirectory;Directory.CreateDirectory(dir);
            var dlg=new Microsoft.Win32.SaveFileDialog{InitialDirectory=dir,FileName=$"Sky-chat-{DateTime.Now:yyyy-MM-dd-HH-mm-ss}"+(markdown?".md":".txt"),Filter=markdown?"Markdown (*.md)|*.md":"Text (*.txt)|*.txt"};
            if(dlg.ShowDialog()==true){await File.WriteAllTextAsync(dlg.FileName,SessionService.Export(snapshot.Entries,markdown,Config.Ui.ShowSpeakerTags,true),new UTF8Encoding(false));Toast("已导出");}
        }catch{Toast("导出失败，请检查目录");}
    }
    public void OpenScreenshotDir(){try{Directory.CreateDirectory(Config.Capture.ScreenshotDirectory);Open(Config.Capture.ScreenshotDirectory);}catch{Toast("无法打开截图目录");}}
    private static void Open(string p){try{Process.Start(new ProcessStartInfo(p){UseShellExecute=true});}catch{}}
    public async Task ImportAsync(IEnumerable<string> paths)
    {
        if(!vision.Ready){Toast("请先在设置中心授权云端识图");return;}
        if(View.SessionId is not string id)return;
        var files=paths.Where(p=>new[]{".png",".jpg",".jpeg"}.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).Take(200).ToArray();
        if(files.Length==0)return;
        // User-selected inputs only; path and hash stay local until the explicit cloud OCR request.
        var images=await Task.Run(()=>{var list=new List<ImportedImage>();foreach(var p in files){try{list.Add(FilenameTimestampParser.Inspect(p));}catch{}}return list.OrderBy(x=>x.ObservedAt).ThenBy(x=>x.Suffix).ThenBy(x=>x.Path,StringComparer.Ordinal).ToArray();});
        int added=0;
        foreach(var img in images)
        {
            if(!vision.Ready)break;
            var t=await Sessions.CreatePendingAsync(id,img,true);
            if(t!=null){added++;_=vision.EnqueueAsync(t);}
        }
        Toast($"批量识图：已加入 {added} 张，重复或不可读 {files.Length-added} 张");
    }
    public Task BrowseImportAsync()
    {
        var dlg=new Microsoft.Win32.OpenFileDialog{Filter="截图 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",Multiselect=true};
        return dlg.ShowDialog()==true?ImportAsync(dlg.FileNames):Task.CompletedTask;
    }
    public async void CancelVision(){await vision.CancelAllAsync();}
    public Task<bool> RetrySaveAsync()=>View.SessionId is string id?Sessions.RetrySaveAsync(id):Task.FromResult(false);
    public void PreviewRegion()
    {
        try{var cfg=Config.Capture;if(cfg.LockedRegion==null)throw new IOException();var r=ScreenCaptureService.Resolve(new CaptureConfig{Mode=CaptureMode.LockedRegion,LockedRegion=cfg.LockedRegion});ToastOverlay.Preview(r);}
        catch{Toast("锁定区无效，请重新框选");}
    }
    public Task LockRegionAsync()=>CaptureAsync(false,true);
    public async Task CaptureAsync(bool ocr,bool lockOnly=false)
    {
        if(sessionDeleting)return;
        if(selecting!=null){selecting.TrySetResult(null);return;}
        if(captureBusy){captureCanceled=true;return;}
        if(View.SessionId is not string id)return;
        captureBusy=true;captureCanceled=false;var at=DateTimeOffset.Now;var oldForeground=Win32Interop.GetForegroundWindow();
        var cfg=configs.Copy().Capture;
        IReadOnlyList<FrozenMonitor>? frames=null;var overlays=new List<RegionOverlayWindow>();Drawing.Bitmap? bitmap=null;
        try
        {
            toast?.Close();
            if(lockOnly||cfg.Mode==CaptureMode.FreeSelect)
            {
                frames=await Task.Run(ScreenCaptureService.Freeze);
                var images=await Task.Run(()=>frames.Select(f=>f.Image()).ToArray());
                if(captureCanceled)return;
                selecting=new(TaskCreationOptions.RunContinuationsAsynchronously);
                for(int i=0;i<frames.Count;i++)
                {
                    var window=new RegionOverlayWindow(frames[i].Monitor,images[i],cfg.AllowOverlayActivateForEsc);
                    window.Finished+=r=>selecting?.TrySetResult(r);overlays.Add(window);window.Show();
                }
                var region=await selecting.Task;selecting=null;foreach(var window in overlays)window.Close();overlays.Clear();
                if(cfg.AllowOverlayActivateForEsc&&oldForeground!=IntPtr.Zero)Win32Interop.SetForegroundWindow(oldForeground);
                if(region==null||captureCanceled)return;
                if(lockOnly){Config.Capture.LockedRegion=region;Config.Capture.Mode=CaptureMode.LockedRegion;SaveConfig();Toast("锁定区域已保存");return;}
                var frame=frames.First(f=>f.Monitor.DeviceName==region.DeviceName);
                bitmap=await Task.Run(()=>ScreenCaptureService.Crop(frame,region));
            }
            else bitmap=await Task.Run(()=>ScreenCaptureService.Capture(ScreenCaptureService.Resolve(cfg)));
            if(captureCanceled)return;
            var img=await Task.Run(()=>ScreenCaptureService.Save(bitmap,cfg.ScreenshotDirectory,at));
            if(ocr)
            {
                if(!vision.Ready){Toast("已存图，请先在设置中完成识图配置与授权");return;}
                var t=await Sessions.CreatePendingAsync(id,img,false);
                if(t!=null)_=vision.EnqueueAsync(t);
                Toast("已存图 · 识图已加入队列");
            }else Toast("截图已保存");
        }
        catch{Toast("截图失败，请检查显示器、区域及保存目录");log.Event("capture_failed");}
        finally{selecting=null;foreach(var window in overlays)window.Close();if(frames!=null)foreach(var f in frames)f.Dispose();bitmap?.Dispose();captureBusy=false;}
    }
    public async Task ExitAsync()
    {
        if(exiting||exitInProgress||sessionDeleting)return;
        exitInProgress=true;NotifyStatus();
        try
        {
            await FlushEditsAsync();await vision.CancelAllAsync();
            if(!await Sessions.FlushAsync()){Toast("仍有未保存记录，请重试保存后退出");return;}
            exiting=true;selecting?.TrySetResult(null);Config.Clipboard.AutoWatchEnabled=false;
            SaveConfig();Application.Current.Shutdown();
        }
        catch{if(!exiting){Toast("退出失败，请检查数据保存状态");log.Event("exit_failed");}}
        finally{exitInProgress=false;if(!exiting)NotifyStatus();}
    }
    public void Dispose(){tray?.Dispose();clipboard.Dispose();hotkeys.Dispose();message.Dispose();_=vision.CancelAllAsync();}
}
