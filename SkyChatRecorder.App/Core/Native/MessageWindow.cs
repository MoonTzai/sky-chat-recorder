using System.Windows.Interop;
namespace SkyChatRecorder.Core.Native;
public sealed class MessageWindow:IDisposable
{
    private readonly HwndSource source;
    public IntPtr Handle=>source.Handle;
    public event Action<int>? Hotkey;
    public event Action? ClipboardUpdate;
    public event Action? DisplayChange;
    public event Action? ShowRequested;
    private readonly uint showMessage;
    public MessageWindow(string name)
    {
        showMessage=Win32Interop.RegisterWindowMessage(name+"_show");
        // Invisible top-level HWND also receives display change and allows explicit second-instance activation.
        source=new HwndSource(new HwndSourceParameters(name){WindowStyle=0,ExtendedWindowStyle=Win32Interop.WS_EX_TOOLWINDOW|Win32Interop.WS_EX_NOACTIVATE,Width=0,Height=0});
        source.AddHook(Hook);
    }
    private IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
    {
        if(msg==Win32Interop.WM_HOTKEY){handled=true;Hotkey?.Invoke(w.ToInt32());}
        else if(msg==Win32Interop.WM_CLIPBOARDUPDATE)ClipboardUpdate?.Invoke();
        else if(msg==Win32Interop.WM_DISPLAYCHANGE)DisplayChange?.Invoke();
        else if((uint)msg==showMessage){handled=true;ShowRequested?.Invoke();}
        return IntPtr.Zero;
    }
    public static void RequestShow(string name)
    {
        var hwnd=Win32Interop.FindWindow(null,name);
        if(hwnd!=IntPtr.Zero)Win32Interop.PostMessage(hwnd,Win32Interop.RegisterWindowMessage(name+"_show"),IntPtr.Zero,IntPtr.Zero);
    }
    public void Dispose()=>source.Dispose();
}
