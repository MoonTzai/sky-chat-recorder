namespace SkyChatRecorder.Core.Models;
public enum EntrySource { Clipboard, Ocr, Manual }
public enum EntryStatus { Done, Pending, Error, Interrupted }
public enum SpeakerRole { Unknown, Me, Other, Custom }
public enum OcrConfidence { Unknown, High, Medium, Low }
public class ChatEntry : INotifyPropertyChanged
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string BatchId {get;set;}=Guid.NewGuid().ToString("N");
    public string SessionId {get;set;}="";
    public DateTimeOffset ObservedAt {get;set;}=DateTimeOffset.Now;
    public long CaptureSequence {get;set;}
    public int MessageIndex {get;set;}
    public string TimeSourceNote {get;set;}="realtime";
    public EntrySource Source {get;set;}
    public EntryStatus Status {get;set;}=EntryStatus.Done;
    public SpeakerRole Speaker {get;set;}
    // Only set for a user-defined speaker. Existing OCR/clipboard roles stay unchanged.
    public string? CustomSpeakerName {get;set;}
    public OcrConfidence Confidence {get;set;}
    public string OriginalText {get;set;}="";
    private string text="";
    public string Text {get=>text;set {if(text!=value){text=value;Changed();}}}
    public bool IsCollapsedDuplicate {get;set;}
    public string? DuplicateOfEntryId {get;set;}
    public bool UserPinned {get;set;}
    public string? ImagePath {get;set;}
    public string? ImageSha256 {get;set;}
    public string? SceneType {get;set;}
    public int AttemptGeneration {get;set;}=1;
    public string? ErrorMessage {get;set;}
    public bool IsImported {get;set;}
    public string? ImportKey {get;set;}
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
    public ChatEntry Copy()=> (ChatEntry)MemberwiseClone();
}
