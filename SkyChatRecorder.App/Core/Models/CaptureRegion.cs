namespace SkyChatRecorder.Core.Models;
public sealed record CaptureRegion(int X,int Y,int Width,int Height,string? DeviceName=null)
{
    public long Right=>(long)X+Width;
    public long Bottom=>(long)Y+Height;
    public bool Contains(CaptureRegion other)=>other.Width>0 && other.Height>0 && other.X>=X && other.Y>=Y && other.Right<=Right && other.Bottom<=Bottom;
}
public sealed record MonitorSnapshot(string DeviceName,CaptureRegion Bounds,uint DpiX,uint DpiY);
