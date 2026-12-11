namespace SkyChatRecorder.Core.Models;
public sealed class SessionDocument
{
    public int SchemaVersion {get;set;}=1;
    public string SessionId {get;set;}=Guid.NewGuid().ToString("N");
    public long Revision {get;set;}
    public long NextCaptureSequence {get;set;}=1;
    public DateTimeOffset CreatedAt {get;set;}=DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt {get;set;}=DateTimeOffset.Now;
    public HashSet<string> ImportedFileHashes {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public List<ChatEntry> Entries {get;set;}=new();
    public List<string> CustomSpeakers {get;set;}=new();
}
public sealed record SessionInfo(string Id, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, int Count)
{
    public override string ToString()=> $"{CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm} · {Count} 条";
}
public sealed record VisionTicket(string SessionId,string BatchId,int AttemptGeneration,long CaptureSequence,
    DateTimeOffset ObservedAt,string ImagePath,string ImageSha256,bool FullResolution);
