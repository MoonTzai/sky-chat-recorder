using System.Runtime.InteropServices;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Native;
namespace SkyChatRecorder.Core.Services;
public sealed class ClipboardService:IDisposable
{
    private readonly MessageWindow message;
    private readonly Func<ClipboardConfig> config;
    private readonly Func<string?> session;
    private readonly Func<string,string,DateTimeOffset,SpeakerRole,Task> append;
    private readonly Action<string> toast;
    private readonly HashSet<uint> consumed=new();private readonly Queue<uint> order=new();
    private readonly ClipboardShiftAttribution shift=new();
    private readonly DispatcherTimer shiftTimer;
    private IntPtr sampledWindow;
    private bool sampledAllowed;
    private bool sampledRestricted;
    private bool listening;
    private uint? lastManualSequence;
    private DateTimeOffset lastManualTime;
    public ClipboardService(MessageWindow m,Func<ClipboardConfig> config,Func<string?> session,Func<string,string,DateTimeOffset,SpeakerRole,Task> append,Action<string> toast)
    {
        message=m;this.config=config;this.session=session;this.append=append;this.toast=toast;
        shiftTimer=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(20)};
        shiftTimer.Tick+=OnShiftSample;
        m.ClipboardUpdate+=OnUpdate;
    }
    public void ResetShiftContext(){shift.Reset();sampledWindow=IntPtr.Zero;sampledAllowed=false;sampledRestricted=false;}
    public bool UpdateListener()
    {
        shiftTimer.Stop();ResetShiftContext();
        if(config().AutoWatchEnabled&&!listening)listening=Win32Interop.AddClipboardFormatListener(message.Handle);
        else if(!config().AutoWatchEnabled&&listening){Win32Interop.RemoveClipboardFormatListener(message.Handle);listening=false;}
        if(listening&&config().AutoWatchEnabled)shiftTimer.Start();
        return !config().AutoWatchEnabled||listening;
    }
    private void Consume(uint n){if(consumed.Add(n)){order.Enqueue(n);while(order.Count>256)consumed.Remove(order.Dequeue());}}
    // One policy for automatic clipboard capture, modifier sampling and event attribution.
    // In unrestricted mode there is no process lookup or independent Shift whitelist.
    public static bool AllowsForeground(ClipboardConfig settings,Func<string?> foregroundProcess)
    {
        if(!settings.RestrictToForegroundProcesses)return true;
        string? name=foregroundProcess();
        return name!=null&&settings.AllowedProcessNames.Any(x=>string.Equals(Path.GetFileNameWithoutExtension(x.Trim()),name,StringComparison.OrdinalIgnoreCase));
    }
    private bool InScope(IntPtr hwnd)=>AllowsForeground(config(),()=>hwnd==IntPtr.Zero?null:Win32Interop.ProcessForWindow(hwnd));
    private bool InScope()=>InScope(Win32Interop.GetForegroundWindow());
    private void OnShiftSample(object? sender,EventArgs e)
    {
        string? sid=session();
        if(!listening||!config().AutoWatchEnabled||sid==null){ResetShiftContext();return;}
        var hwnd=Win32Interop.GetForegroundWindow();
        // Reset grace when the foreground window or the shared restriction setting changes.
        bool restricted=config().RestrictToForegroundProcesses;
        if(hwnd!=sampledWindow||restricted!=sampledRestricted)
        {
            shift.Reset();sampledWindow=hwnd;sampledRestricted=restricted;sampledAllowed=InScope(hwnd);
        }
        if(hwnd==IntPtr.Zero||!sampledAllowed){shift.Reset();return;}
        bool down=Win32Interop.IsShiftDown();
        if(Win32Interop.GetForegroundWindow()!=hwnd){ResetShiftContext();return;}
        shift.Sample(hwnd,sid,Environment.TickCount64,down);
    }
    private SpeakerRole ClassifyAutomatic(string sid)
    {
        var hwnd=Win32Interop.GetForegroundWindow();
        // Recheck actual scope on the clipboard event rather than trusting the timer cache.
        if(hwnd==IntPtr.Zero||!InScope(hwnd)){ResetShiftContext();return SpeakerRole.Unknown;}
        bool down=Win32Interop.IsShiftDown();
        if(Win32Interop.GetForegroundWindow()!=hwnd){ResetShiftContext();return SpeakerRole.Unknown;}
        return shift.Classify(hwnd,sid,Environment.TickCount64,down);
    }
    private async void OnUpdate()
    {
        if(!listening||!config().AutoWatchEnabled||!InScope()){ResetShiftContext();return;}
        try{await CaptureAsync(true);}catch{toast("剪贴板采集失败");}
    }
    public async Task CaptureAsync(bool automatic=false)
    {
        uint seq=Win32Interop.GetClipboardSequenceNumber();string? sid=session();var at=DateTimeOffset.Now;
        bool AlreadyConsumed()=>consumed.Contains(seq)&&!( !automatic && lastManualSequence==seq && (DateTimeOffset.Now-lastManualTime).TotalSeconds>=config().ManualHotkeyDebounceSeconds );
        if(seq==0||sid==null||AlreadyConsumed()){if(!automatic)toast("该次复制已记录或剪贴板不可用");return;}
        if(automatic&&(!listening||!config().AutoWatchEnabled||!InScope()))return;
        // Freeze attribution at the accepted clipboard event, before any asynchronous read retry.
        SpeakerRole speaker=automatic?ClassifyAutomatic(sid):SpeakerRole.Unknown;
        for(int i=0;i<5;i++)
        {
            if(seq!=Win32Interop.GetClipboardSequenceNumber()||(automatic&&(!listening||!config().AutoWatchEnabled||!InScope()||session()!=sid)))return;
            try
            {
                string text=Clipboard.ContainsText(TextDataFormat.UnicodeText)?Clipboard.GetText(TextDataFormat.UnicodeText):"";
                if(seq!=Win32Interop.GetClipboardSequenceNumber())return;
                if(AlreadyConsumed())return;
                if(string.IsNullOrWhiteSpace(text))return;
                Consume(seq);if(!automatic){lastManualSequence=seq;lastManualTime=at;}await append(sid,text,at,speaker);if(!automatic)toast("已采集剪贴板");return;
            }
            catch(COMException){await Task.Delay(20);}
        }
        toast("剪贴板忙，请重试");
    }
    public async Task SetTextInternal(string text)
    {
        if(string.IsNullOrEmpty(text))return;
        for(int i=0;i<5;i++){try{Clipboard.SetText(text,TextDataFormat.UnicodeText);Consume(Win32Interop.GetClipboardSequenceNumber());return;}catch(COMException){await Task.Delay(20);}}
        toast("复制失败，剪贴板忙");
    }
    public void Dispose()
    {
        shiftTimer.Stop();shiftTimer.Tick-=OnShiftSample;ResetShiftContext();
        message.ClipboardUpdate-=OnUpdate;if(listening)Win32Interop.RemoveClipboardFormatListener(message.Handle);
    }
}
