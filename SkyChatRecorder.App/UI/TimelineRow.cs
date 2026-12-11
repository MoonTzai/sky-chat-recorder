using SkyChatRecorder.Core.Models;

namespace SkyChatRecorder.UI;

public sealed class TimelineRow : INotifyPropertyChanged
{
    public string Key { get; }
    public ChatEntry? Entry { get; private set; }
    public string Label { get; private set; } = "";
    public string Kind { get; private set; } = "";
    public List<ChatEntry> Group { get; private set; } = new();

    public TimelineRow(string key) { Key = key; }

    public void Update(ChatEntry? entry, string kind, string label, List<ChatEntry>? group = null)
    {
        Entry = entry;
        Kind = kind;
        Label = label;
        Group = group ?? new();
        if (Entry != null && !HasDraft) editText = Entry.Text;
        if (Entry == null || Entry.Status != EntryStatus.Done) isEditing = false;
        Changed(null);
    }

    private string editText = "";
    private bool isEditing;

    public bool HasDraft { get; set; }

    public string EditText
    {
        get => editText;
        set
        {
            if (editText != value)
            {
                editText = value;
                HasDraft = true;
                Changed();
                Changed(nameof(DisplayText));
            }
        }
    }

    public string DisplayText => string.IsNullOrEmpty(editText) ? (Entry?.Text ?? "") : editText;

    public bool IsEditing
    {
        get => isEditing;
        set
        {
            if (isEditing != value)
            {
                isEditing = value;
                Changed();
                Changed(nameof(ReadingTextVisibility));
                Changed(nameof(EditingBoxVisibility));
            }
        }
    }

    public string Time => Entry == null ? "" : Entry.ObservedAt.LocalDateTime.ToString("HH:mm:ss");
    public string Source => Entry?.Source switch { EntrySource.Clipboard => "剪贴板", EntrySource.Ocr => "识图", _ => "手动" };
    public string Speaker => Entry==null?"未标注":SpeakerChoice.Of(Entry).Label;
    public string SpeakerBadge => Entry?.Speaker is null or SpeakerRole.Unknown?"":Speaker;
    public string SpeakerKind => Entry?.Speaker switch { SpeakerRole.Me => "me", SpeakerRole.Other => "other", SpeakerRole.Custom => "custom", _ => "unknown" };
    public Visibility SpeakerBadgeVisibility => Entry?.Status == EntryStatus.Done && Entry.Speaker != SpeakerRole.Unknown ? Visibility.Visible : Visibility.Collapsed;

    public string Info => Entry?.Status switch
    {
        EntryStatus.Pending => "识图中…",
        EntryStatus.Error => "识图失败 · " + Entry.ErrorMessage,
        EntryStatus.Interrupted => "上次中断 · 点击重试",
        _ => Entry?.Confidence == OcrConfidence.Low
            ? "低置信度 · 建议核对或原图重试"
            : Entry?.IsCollapsedDuplicate == true
                ? "疑似重复 · 原始证据已保留"
                : ""
    };

    public string StatusKind => Entry?.Status switch
    {
        EntryStatus.Pending => "pending",
        EntryStatus.Error => "error",
        EntryStatus.Interrupted => "interrupted",
        _ => Entry?.Confidence == OcrConfidence.Low
            ? "low"
            : Entry?.IsCollapsedDuplicate == true
                ? "duplicate"
                : ""
    };

    public string Original => Entry?.OriginalText ?? "";
    public bool IsPinned => Entry?.UserPinned == true;
    public Visibility PinnedVisibility => Entry?.Status == EntryStatus.Done && Entry.UserPinned ? Visibility.Visible : Visibility.Collapsed;

    public Visibility EntryVisibility => Entry == null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility DateVisibility => Kind == "date" ? Visibility.Visible : Visibility.Collapsed;
    public Visibility GroupVisibility => Kind == "group" ? Visibility.Visible : Visibility.Collapsed;
    public Visibility TextVisibility => Entry?.Status == EntryStatus.Done ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ReadingTextVisibility => Entry?.Status == EntryStatus.Done && !IsEditing ? Visibility.Visible : Visibility.Collapsed;
    public Visibility EditingBoxVisibility => Entry?.Status == EntryStatus.Done && IsEditing ? Visibility.Visible : Visibility.Collapsed;

    public Visibility OriginalVisibility =>
        Entry != null && (Entry.IsCollapsedDuplicate || (!string.IsNullOrEmpty(Entry.OriginalText) && !string.Equals(Entry.OriginalText, Entry.Text, StringComparison.Ordinal)))
            ? Visibility.Visible
            : Visibility.Collapsed;

    public Visibility RestoreVisibility => Entry?.IsCollapsedDuplicate == true ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ImageVisibility => Entry?.ImagePath != null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility RetryVisibility => Entry?.Status is EntryStatus.Error or EntryStatus.Interrupted ? Visibility.Visible : Visibility.Collapsed;
    public Visibility FullRetryVisibility => Entry?.ImagePath != null && (Entry.Status is EntryStatus.Error or EntryStatus.Interrupted || Entry.Confidence == OcrConfidence.Low) ? Visibility.Visible : Visibility.Collapsed;
    public Visibility InfoVisibility => string.IsNullOrEmpty(Info) ? Visibility.Collapsed : Visibility.Visible;
    public Visibility CancelVisibility => Entry?.Status == EntryStatus.Pending ? Visibility.Visible : Visibility.Collapsed;

    public Visibility RecoveryBarVisibility =>
        RestoreVisibility == Visibility.Visible ||
        RetryVisibility == Visibility.Visible ||
        FullRetryVisibility == Visibility.Visible ||
        CancelVisibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;

    public event PropertyChangedEventHandler? PropertyChanged;
    public void Changed([CallerMemberName] string? p = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
}
