namespace SkyChatRecorder.Core.Models;
public enum CaptureMode {FullScreen, LockedRegion, FreeSelect}
public sealed class AppConfig
{
    public HotkeyConfig Hotkeys {get;set;}=new();
    public CaptureConfig Capture {get;set;}=new();
    public ClipboardConfig Clipboard {get;set;}=new();
    public LlmConfig Llm {get;set;}=new();
    public UiConfig Ui {get;set;}=new();
}
public sealed class HotkeyConfig
{
    public string ClipboardCapture {get;set;}="F8";
    public string ScreenshotOnly {get;set;}="F9";
    public string ScreenshotAndOcr {get;set;}="F10";
    public string ToggleFloatingClickThrough {get;set;}="Alt+L";
    public string ToggleClipboardWatch {get;set;}="F7";
    // Preserve the existing registration IDs (1–4); the listener toggle is ID 5.
    public string[] Values()=>new[]{ClipboardCapture,ScreenshotOnly,ScreenshotAndOcr,ToggleFloatingClickThrough,ToggleClipboardWatch};
}
public sealed class CaptureConfig
{
    public CaptureMode Mode {get;set;}=CaptureMode.FreeSelect;
    public string ScreenshotDirectory {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"SkyChatRecorder");
    public string ExportDirectory {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"SkyChatRecorder");
    public string? TargetMonitorDeviceName {get;set;}
    public CaptureRegion? LockedRegion {get;set;}
    public bool AutoOcrOnScreenshot {get;set;}
    public bool AllowOverlayActivateForEsc {get;set;}
}
public sealed class ClipboardConfig
{
    public bool AutoWatchEnabled {get;set;}
    public bool RestrictToForegroundProcesses {get;set;}=true;
    public List<string> AllowedProcessNames {get;set;}=new(){"Sky","scrcpy"};
    public int ManualHotkeyDebounceSeconds {get;set;}=2;
}
public sealed class LlmConnectionProfile
{
    public string ModelName {get;set;}="";
    public string ApiKeyEncrypted {get;set;}="";
    public int? MaxOutputTokens {get;set;}
}
public sealed class LlmConfig
{
    // Null is the legacy schema; infer the provider without changing its saved connection.
    public string? ProviderId {get;set;}
    public Dictionary<string,LlmConnectionProfile> SavedConnections {get;set;}=new(StringComparer.Ordinal);
    public string? LastCustomBaseUrl {get;set;}
    public int? MaxOutputTokens {get;set;}
    public string BaseUrl {get;set;}="https://api.openai.com/v1";
    public string ApiKeyEncrypted {get;set;}="";
    public string ModelName {get;set;}="gpt-4o-mini";
    public bool CloudOcrAuthorized {get;set;}
    public string? AuthorizedBaseUrl {get;set;}
    public int TimeoutSeconds {get;set;}=30;
    public int MaxRetries {get;set;}=2;
    public int MaxConcurrency {get;set;}=2;
    public bool UseJpegForApi {get;set;}
    public int MaxPayloadBytes {get;set;}=15*1024*1024;
}
public sealed class UiConfig
{
    public double FloatingOpacity {get;set;}=.85;
    public double FloatingWidth {get;set;}=310;
    public double FloatingHeight {get;set;}=460;
    public double? FloatingLeft {get;set;}
    public double? FloatingTop {get;set;}
    public bool ShowSpeakerTags {get;set;}=true;
    public bool MinimizeToTrayOnClose {get;set;}=true;
    public string Theme {get;set;}="Light";
    public string? LastSessionId {get;set;}
}
