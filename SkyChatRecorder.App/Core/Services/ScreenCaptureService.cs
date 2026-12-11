using Drawing=System.Drawing;
using System.Drawing.Imaging;
using PixelFormat=System.Drawing.Imaging.PixelFormat;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using SkyChatRecorder.Core.Models;
using CaptureMode=SkyChatRecorder.Core.Models.CaptureMode;
using SkyChatRecorder.Core.Native;
namespace SkyChatRecorder.Core.Services;
public sealed class FrozenMonitor:IDisposable
{
    public MonitorSnapshot Monitor{get;}
    public Drawing.Bitmap Bitmap{get;}
    public FrozenMonitor(MonitorSnapshot monitor,Drawing.Bitmap bitmap){Monitor=monitor;Bitmap=bitmap;}
    public BitmapSource Image()
    {
        using var s=new MemoryStream();Bitmap.Save(s,ImageFormat.Png);s.Position=0;var i=new BitmapImage();i.BeginInit();i.CacheOption=BitmapCacheOption.OnLoad;i.StreamSource=s;i.EndInit();i.Freeze();return i;
    }
    public void Dispose()=>Bitmap.Dispose();
}
public static class ScreenCaptureService
{
    public static IReadOnlyList<MonitorSnapshot> Monitors()
    {
        var result=new List<MonitorSnapshot>();
        Win32Interop.MonitorEnumProc callback=(IntPtr h,IntPtr dc,ref Win32Interop.RECT rect,IntPtr data)=>{
            var info=new Win32Interop.MONITORINFOEX{cbSize=Marshal.SizeOf<Win32Interop.MONITORINFOEX>(),szDevice=""};
            if(!Win32Interop.GetMonitorInfo(h,ref info))return true;
            uint x=96,y=96;try{if(Win32Interop.GetDpiForMonitor(h,0,out x,out y)!=0)x=y=96;}catch{x=y=96;}
            var r=info.rcMonitor;result.Add(new(info.szDevice,new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top,info.szDevice),x,y));return true;
        };
        if(!Win32Interop.EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,callback,IntPtr.Zero)||result.Count==0)throw new IOException("无法获取显示器。");
        return result;
    }
    public static Drawing.Bitmap Capture(CaptureRegion region)
    {
        if(region.Width<1||region.Height<1||(long)region.Width*region.Height>100_000_000)throw new IOException("截图区域不合法。");
        var bitmap=new Drawing.Bitmap(region.Width,region.Height,PixelFormat.Format32bppRgb);
        try
        {
            using var graphics=Drawing.Graphics.FromImage(bitmap);IntPtr src=Win32Interop.GetDC(IntPtr.Zero);
            if(src==IntPtr.Zero)throw new IOException("屏幕设备上下文不可用。");
            try{IntPtr dest=graphics.GetHdc();try{if(!Win32Interop.BitBlt(dest,0,0,region.Width,region.Height,src,region.X,region.Y,0x00CC0020))throw new IOException("屏幕采集失败。");}finally{graphics.ReleaseHdc(dest);}}
            finally{Win32Interop.ReleaseDC(IntPtr.Zero,src);}
            return bitmap;
        }
        catch{bitmap.Dispose();throw;}
    }
    public static IReadOnlyList<FrozenMonitor> Freeze()
    {
        var list=new List<FrozenMonitor>();try{foreach(var m in Monitors())list.Add(new(m,Capture(m.Bounds)));return list;}catch{foreach(var m in list)m.Dispose();throw;}
    }
    public static CaptureRegion Resolve(CaptureConfig config)
    {
        var monitors=Monitors();
        if(config.Mode==CaptureMode.LockedRegion)
        {
            var r=config.LockedRegion;
            if(r==null||!monitors.Any(m=>(r.DeviceName==null||r.DeviceName==m.DeviceName)&&m.Bounds.Contains(r)))throw new IOException("锁定区域已失效，请重新框选。");
            return r;
        }
        if(!string.IsNullOrEmpty(config.TargetMonitorDeviceName))return monitors.FirstOrDefault(m=>m.DeviceName==config.TargetMonitorDeviceName)?.Bounds??throw new IOException("目标显示器已移除。");
        Win32Interop.GetCursorPos(out var p);return monitors.FirstOrDefault(m=>p.X>=m.Bounds.X&&p.X<m.Bounds.Right&&p.Y>=m.Bounds.Y&&p.Y<m.Bounds.Bottom)?.Bounds??monitors[0].Bounds;
    }
    public static Drawing.Bitmap Crop(FrozenMonitor frame,CaptureRegion r)
    {
        var b=frame.Monitor.Bounds;if(!b.Contains(r))throw new IOException("裁切区域越界。");
        return frame.Bitmap.Clone(new Drawing.Rectangle(r.X-b.X,r.Y-b.Y,r.Width,r.Height),PixelFormat.Format32bppRgb);
    }
    public static ImportedImage Save(Drawing.Bitmap bitmap,string dir,DateTimeOffset at)
    {
        Directory.CreateDirectory(dir);string tmp=Path.Combine(dir,".sky-"+Guid.NewGuid().ToString("N")+".tmp");string stem=at.LocalDateTime.ToString("yyyy-MM-dd-HH-mm-ss");
        try
        {
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){bitmap.Save(f,ImageFormat.Png);f.Flush(true);}
            for(int i=0;i<10000;i++)
            {
                string path=Path.Combine(dir,stem+(i==0?"":$"_{i:D2}")+".png");
                try{File.Move(tmp,path,false);return new(path,FilenameTimestampParser.HashFile(path),at,i,"realtime");}
                catch(IOException) when(File.Exists(path)){}
            }
            throw new IOException("截图命名冲突过多。");
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
