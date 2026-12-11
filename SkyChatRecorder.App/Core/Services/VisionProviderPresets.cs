using SkyChatRecorder.Core.Models;
namespace SkyChatRecorder.Core.Services;

public sealed record VisionProviderPreset(string Id,string Name,string BaseUrl,string[] Models,string Hint)
{
    public override string ToString()=>Name;
}

// Provider destinations follow the Coach R05 contract. The suggested models are
// image-capable examples for OCR, not a claim that every model on an endpoint is visual.
public static class VisionProviderPresets
{
    public static readonly IReadOnlyList<VisionProviderPreset> All=Array.AsReadOnly(new[]
    {
        new VisionProviderPreset("deepseek","DeepSeek","https://api.deepseek.com",new[]{"deepseek-flash"},"Flash 支持图片理解；V4 Pro 不作为视觉预设。"),
        new VisionProviderPreset("openai","OpenAI","https://api.openai.com/v1",new[]{"gpt-4o-mini","gpt-4o","gpt-4.1"},"OpenAI 兼容视觉对话接口。"),
        new VisionProviderPreset("kimi","Kimi / Moonshot","https://api.moonshot.cn/v1",new[]{"kimi-k3","kimi-k2.6"},"使用 Moonshot 开放平台 Key；视觉模型可手动填写。"),
        new VisionProviderPreset("glm","智谱 GLM","https://open.bigmodel.cn/api/paas/v4",new[]{"glm-4.6v-flash","glm-4.6v","glm-4.6v-flashx","glm-5v-turbo"},"选择支持 Base64 图片输入的 GLM-V 模型。"),
        new VisionProviderPreset("gemini","Google Gemini","https://generativelanguage.googleapis.com/v1beta/openai",new[]{"gemini-3-flash-preview","gemini-2.5-flash","gemini-2.5-pro"},"沿用 Coach R05 官方 OpenAI 兼容聊天路由。"),
        new VisionProviderPreset("aliyun-cn","阿里云百炼 / 中国","https://dashscope.aliyuncs.com/compatible-mode/v1",new[]{"qwen3-vl-plus","qwen-vl-max","qwen-vl-plus"},"使用对应地域的 Key；工作空间专属地址请选自定义。"),
        new VisionProviderPreset("aliyun-intl","阿里云百炼 / 国际","https://dashscope-intl.aliyuncs.com/compatible-mode/v1",new[]{"qwen3-vl-plus","qwen-vl-max","qwen-vl-plus"},"国际地域 Key 与国内 Key 分开保存。专属地址请选自定义。"),
        new VisionProviderPreset("custom","自定义 OpenAI 兼容 API","",Array.Empty<string>(),"手填 Base URL、支持图片输入的模型及自己的 API Key。")
    });
    public static VisionProviderPreset Find(string? id)=>All.FirstOrDefault(p=>p.Id==id)??All[^1];
    public static string NormalizeBase(string value)
    {
        var raw=value.Trim().TrimEnd('/');
        const string suffix="/chat/completions";
        if(raw.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))raw=raw[..^suffix.Length].TrimEnd('/');
        if(!Uri.TryCreate(raw,UriKind.Absolute,out var uri)||uri.UserInfo.Length!=0||uri.Query.Length!=0||uri.Fragment.Length!=0||
            (uri.Scheme!="https"&&!(uri.Scheme=="http"&&uri.IsLoopback)))
            throw new InvalidOperationException("仅支持 HTTPS 或本地回环 HTTP 接口。");
        return uri.AbsoluteUri.TrimEnd('/');
    }
    public static string ResolveProvider(string? id,string baseUrl)
    {
        if(!string.IsNullOrWhiteSpace(id))return Find(id).Id;
        try{var normalized=NormalizeBase(baseUrl);return All.FirstOrDefault(p=>p.Id!="custom"&&p.BaseUrl==normalized)?.Id??"custom";}
        catch{return "custom";}
    }
    public static string ValidateConnection(string? id,string baseUrl)
    {
        var normalized=NormalizeBase(baseUrl);
        var preset=Find(id);
        if(preset.Id!="custom"&&normalized!=preset.BaseUrl)
            throw new FormatException("预设供应商与接口地址不一致，请选择自定义接口。");
        return normalized;
    }
    public static string ProfileId(string? id,string baseUrl)=>Find(id).Id+"|"+ValidateConnection(id,baseUrl);
    public static string? TryProfileId(string? id,string baseUrl)
    {
        try{return ProfileId(id,baseUrl);}catch{return null;}
    }
    public static LlmConnectionProfile? GetSaved(LlmConfig config,string? id,string baseUrl)
    {
        var identity=TryProfileId(id,baseUrl);
        return identity!=null&&config.SavedConnections.TryGetValue(identity,out var profile)?profile:null;
    }
    public static void Remember(LlmConfig config,string? id,string baseUrl,string model,string encryptedKey,int? outputLimit=null)
    {
        string? identity=TryProfileId(id,baseUrl);
        if(identity==null)return;
        config.SavedConnections[identity]=new LlmConnectionProfile{ModelName=model,ApiKeyEncrypted=encryptedKey,MaxOutputTokens=outputLimit};
    }
    // Native client only sends a provider-specific parameter to its exact official
    // destination; explicit custom connections retain the generic contract.
    public static void ApplyRequestOptions(LlmConfig config,Dictionary<string,object> body)
    {
        string provider=ResolveProvider(config.ProviderId,config.BaseUrl);
        if(provider!="custom")ValidateConnection(provider,config.BaseUrl);
        if(provider=="deepseek"&&config.ModelName=="deepseek-flash")
            body["thinking"]=new{type="disabled"};
        if(config.MaxOutputTokens is int limit&&limit>0)
            body[provider is "openai" or "gemini" or "kimi"?"max_completion_tokens":"max_tokens"]=limit;
    }
}
