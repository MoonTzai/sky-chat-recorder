using System.Security.Cryptography;
using SkyChatRecorder.Core.Models;
namespace SkyChatRecorder.Core.Services;
public sealed class ConfigService
{
    private readonly string file;
    public string? RecoveryNotice {get;private set;}
    public AppConfig Config {get;private set;}
    public ConfigService(string root)
    {
        file=Path.Combine(root,"config.json");Config=new();
        if(!File.Exists(file)&&!File.Exists(file+".bak"))return;
        try{Config=AtomicJson.Read<AppConfig>(file);Validate(Config);}
        catch
        {
            try{Config=AtomicJson.Read<AppConfig>(file+".bak");Validate(Config);AtomicJson.Write(file,Config,true);RecoveryNotice="配置已从备份恢复。";}
            catch{throw new InvalidDataException("配置和备份均无法读取；请先恢复配置文件。");}
        }
    }
    public static void Validate(AppConfig c)
    {
        if(c.Hotkeys==null||c.Clipboard==null||c.Capture==null||c.Llm==null||c.Ui==null)throw new InvalidDataException("配置不完整。");
        c.Ui.FloatingOpacity=Math.Clamp(c.Ui.FloatingOpacity,.3,1);
        c.Ui.FloatingWidth=Math.Clamp(c.Ui.FloatingWidth,240,1200);c.Ui.FloatingHeight=Math.Clamp(c.Ui.FloatingHeight,180,1600);
        c.Llm.TimeoutSeconds=Math.Clamp(c.Llm.TimeoutSeconds,5,300);c.Llm.MaxConcurrency=Math.Clamp(c.Llm.MaxConcurrency,1,8);
        c.Llm.MaxRetries=Math.Clamp(c.Llm.MaxRetries,0,5);c.Llm.MaxPayloadBytes=Math.Clamp(c.Llm.MaxPayloadBytes,1_048_576,32*1024*1024);
        c.Clipboard.ManualHotkeyDebounceSeconds=Math.Clamp(c.Clipboard.ManualHotkeyDebounceSeconds,0,30);
        if(c.Clipboard.AllowedProcessNames==null)c.Clipboard.AllowedProcessNames=new(){"Sky","scrcpy"};
        c.Llm.SavedConnections??=new(StringComparer.Ordinal);
        if(c.Llm.MaxOutputTokens is <=0 or >1048576)c.Llm.MaxOutputTokens=null;
        if(c.Llm.AuthorizedBaseUrl!=c.Llm.BaseUrl)c.Llm.CloudOcrAuthorized=false;
        // Do not automatically rewrite a saved URL or transfer its key to a different preset.
        if(c.Llm.ProviderId!=null)
        {
            try{VisionProviderPresets.ValidateConnection(c.Llm.ProviderId,c.Llm.BaseUrl);}
            catch{c.Llm.CloudOcrAuthorized=false;}
        }
    }
    public void Save(AppConfig config){Validate(config);AtomicJson.Write(file,config);Config=config;}
    public AppConfig Copy()=>JsonSerializer.Deserialize<AppConfig>(JsonSerializer.Serialize(Config,AtomicJson.Options),AtomicJson.Options)!;
    public static string Encrypt(string key)=>string.IsNullOrEmpty(key)?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));
    public static string Decrypt(string key)=>string.IsNullOrEmpty(key)?"":Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(key),null,DataProtectionScope.CurrentUser));
}
