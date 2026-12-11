using SkyChatRecorder.Core.Models;
namespace SkyChatRecorder.Core.Services;

/// <summary>
/// A short, in-memory modifier grace period for explicit clipboard recording.
/// Never records a key history, and never carries attribution across windows or sessions.
/// </summary>
public sealed class ClipboardShiftAttribution
{
    public const long ReleaseGraceMilliseconds=150;
    private IntPtr window;
    private string? session;
    private long? lastDown;

    public void Reset(){window=IntPtr.Zero;session=null;lastDown=null;}

    public void Sample(IntPtr foreground,string? sessionId,long now,bool shiftDown)
    {
        if(foreground==IntPtr.Zero||string.IsNullOrEmpty(sessionId)){Reset();return;}
        if(window!=foreground||session!=sessionId){Reset();window=foreground;session=sessionId;}
        if(shiftDown)lastDown=now;
        else if(lastDown is long previous&&(now<previous||now-previous>ReleaseGraceMilliseconds))lastDown=null;
    }

    public SpeakerRole Classify(IntPtr foreground,string? sessionId,long now,bool shiftDown)
    {
        Sample(foreground,sessionId,now,shiftDown);
        if(window==IntPtr.Zero||session==null)return SpeakerRole.Unknown;
        if(shiftDown)return SpeakerRole.Other;
        if(lastDown is long previous&&now>=previous&&now-previous<=ReleaseGraceMilliseconds)
        {
            // A released modifier can attribute at most one delayed clipboard event.
            lastDown=null;return SpeakerRole.Other;
        }
        return SpeakerRole.Unknown;
    }
}
