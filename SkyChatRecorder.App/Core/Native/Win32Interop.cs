using System.Runtime.InteropServices;
using System.Diagnostics;
namespace SkyChatRecorder.Core.Native;
public static class Win32Interop
{
    public const int WM_HOTKEY=0x0312,WM_CLIPBOARDUPDATE=0x031D,WM_MOUSEACTIVATE=0x0021,WM_DPICHANGED=0x02E0,WM_DISPLAYCHANGE=0x007E;
    public const int GWL_EXSTYLE=-20,WS_EX_LAYERED=0x80000,WS_EX_TRANSPARENT=0x20,WS_EX_NOACTIVATE=0x08000000,WS_EX_TOOLWINDOW=0x80,MA_NOACTIVATE=3;
    public const uint SWP_NOACTIVATE=0x0010,SWP_SHOWWINDOW=0x0040,SWP_NOZORDER=0x0004;
    [StructLayout(LayoutKind.Sequential)] public struct POINT{public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] public struct RECT{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    public struct MONITORINFOEX{public int cbSize;public RECT rcMonitor,rcWork;public uint dwFlags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string szDevice;}
    public delegate bool MonitorEnumProc(IntPtr monitor,IntPtr hdc,ref RECT rect,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)]public static extern bool RegisterHotKey(IntPtr hWnd,int id,uint fsModifiers,uint vk);
    [DllImport("user32.dll",SetLastError=true)]public static extern bool UnregisterHotKey(IntPtr hWnd,int id);
    [DllImport("user32.dll",SetLastError=true)]public static extern bool AddClipboardFormatListener(IntPtr hWnd);
    [DllImport("user32.dll",SetLastError=true)]public static extern bool RemoveClipboardFormatListener(IntPtr hWnd);
    [DllImport("user32.dll")]public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int virtualKey);
    // Read only the current high bit of VK_SHIFT; no hook, character or key history.
    public static bool IsShiftDown()=>(GetAsyncKeyState(0x10)&0x8000)!=0;
    [DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint pid);
    [DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]public static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")]public static extern bool EnumDisplayMonitors(IntPtr hdc,IntPtr clip,MonitorEnumProc proc,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern bool GetMonitorInfo(IntPtr monitor,ref MONITORINFOEX info);
    [DllImport("shcore.dll")]public static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]public static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]public static extern IntPtr SetWindowLongPtr(IntPtr hwnd,int index,IntPtr value);
    [DllImport("user32.dll",SetLastError=true)]public static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll",SetLastError=true)]public static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll",SetLastError=true)]public static extern IntPtr FindWindow(string? className,string? title);
    [DllImport("user32.dll")]public static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")]public static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll",SetLastError=true)]public static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint rop);
    public static string? ForegroundProcess()=>ProcessForWindow(GetForegroundWindow());
    public static string? ProcessForWindow(IntPtr hwnd)
    {
        try{GetWindowThreadProcessId(hwnd,out uint pid);if(pid==0)return null;using var p=Process.GetProcessById((int)pid);return p.ProcessName;}catch{return null;}
    }
    public static void SetStyle(IntPtr hwnd,int add,int remove=0)
    {
        long s=GetWindowLongPtr(hwnd,GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd,GWL_EXSTYLE,new IntPtr((s|(long)(uint)add)&~(long)(uint)remove));
    }
}
