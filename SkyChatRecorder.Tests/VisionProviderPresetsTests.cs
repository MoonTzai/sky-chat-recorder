using Xunit;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
public class VisionProviderPresetsTests
{
    [Theory]
    [InlineData("deepseek","https://api.deepseek.com","deepseek-flash","max_tokens")]
    [InlineData("openai","https://api.openai.com/v1","gpt-4o-mini","max_completion_tokens")]
    [InlineData("kimi","https://api.moonshot.cn/v1","kimi-k3","max_completion_tokens")]
    [InlineData("glm","https://open.bigmodel.cn/api/paas/v4","glm-4.6v-flash","max_tokens")]
    [InlineData("gemini","https://generativelanguage.googleapis.com/v1beta/openai","gemini-3-flash-preview","max_completion_tokens")]
    [InlineData("aliyun-cn","https://dashscope.aliyuncs.com/compatible-mode/v1","qwen3-vl-plus","max_tokens")]
    [InlineData("aliyun-intl","https://dashscope-intl.aliyuncs.com/compatible-mode/v1","qwen3-vl-plus","max_tokens")]
    public async Task PresetUsesExactDestinationAndProviderParameters(string id,string url,string model,string budgetField)
    {
        var preset=VisionProviderPresets.Find(id);Assert.Equal(url,preset.BaseUrl);Assert.Equal(model,preset.Models[0]);
        var cfg=new LlmConfig{ProviderId=id,BaseUrl=url,AuthorizedBaseUrl=url,ApiKeyEncrypted="test",CloudOcrAuthorized=true,ModelName=model,MaxOutputTokens=4096};
        using var service=new VisionService(cfg,"synthetic-key",new MockHandler(async (request,token)=>{
            Assert.Equal(url+"/chat/completions",request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer",request.Headers.Authorization!.Scheme);Assert.Equal("synthetic-key",request.Headers.Authorization.Parameter);
            using var doc=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var root=doc.RootElement;
            Assert.Equal(model,root.GetProperty("model").GetString());
            Assert.Equal(4096,root.GetProperty(budgetField).GetInt32());
            Assert.Equal("data:image/png;base64,AA==",root.GetProperty("messages")[1].GetProperty("content")[1].GetProperty("image_url").GetProperty("url").GetString());
            if(id=="deepseek")Assert.Equal("disabled",root.GetProperty("thinking").GetProperty("type").GetString());
            else Assert.False(root.TryGetProperty("thinking",out _));
            return Reply();
        }));
        Assert.Equal("none",(await service.RecognizeDataAsync("data:image/png;base64,AA==",CancellationToken.None)).SceneType);
    }
    [Fact] public void ProfilesIsolateProviderAndExactCustomEndpoint()
    {
        var c=new LlmConfig();var ds=VisionProviderPresets.Find("deepseek").BaseUrl;
        VisionProviderPresets.Remember(c,"deepseek",ds,"deepseek-flash","cipher-ds");
        VisionProviderPresets.Remember(c,"custom",ds,"other","cipher-custom");
        VisionProviderPresets.Remember(c,"custom","https://example.invalid/v1","local-1","cipher-1");
        VisionProviderPresets.Remember(c,"custom","https://example.invalid/v2","local-2","cipher-2");
        var restored=JsonSerializer.Deserialize<LlmConfig>(JsonSerializer.Serialize(c))!;
        Assert.Equal("cipher-ds",VisionProviderPresets.GetSaved(restored,"deepseek",ds)!.ApiKeyEncrypted);
        Assert.Equal("cipher-custom",VisionProviderPresets.GetSaved(restored,"custom",ds)!.ApiKeyEncrypted);
        Assert.Equal("cipher-1",VisionProviderPresets.GetSaved(restored,"custom","https://example.invalid/v1/chat/completions")!.ApiKeyEncrypted);
        Assert.Equal("cipher-2",VisionProviderPresets.GetSaved(restored,"custom","https://example.invalid/v2")!.ApiKeyEncrypted);
        Assert.Null(VisionProviderPresets.GetSaved(restored,"openai",VisionProviderPresets.Find("openai").BaseUrl));
        Assert.Null(VisionProviderPresets.GetSaved(restored,"custom","https://example.invalid/v3"));
        Assert.Equal("custom",VisionProviderPresets.ResolveProvider("custom",ds));
    }
    [Fact] public async Task MismatchedPresetNeverSendsKeyOrImage()
    {
        var cfg=new LlmConfig{ProviderId="deepseek",BaseUrl="https://example.invalid/v1",AuthorizedBaseUrl="https://example.invalid/v1",CloudOcrAuthorized=true,ApiKeyEncrypted="test"};
        int requests=0;using var service=new VisionService(cfg,"synthetic-key",new MockHandler((_,_)=>{requests++;return Task.FromResult(Reply());}));
        await Assert.ThrowsAnyAsync<Exception>(()=>service.RecognizeDataAsync("synthetic-image",CancellationToken.None));
        Assert.Equal(0,requests);
    }
    [Fact] public void LegacyPreservedAndCustomParametersRemainGeneric()
    {
        var c=JsonSerializer.Deserialize<LlmConfig>("{\"BaseUrl\":\"https://api.openai.com/v1\",\"ModelName\":\"legacy\"}")!;
        Assert.Equal("openai",VisionProviderPresets.ResolveProvider(c.ProviderId,c.BaseUrl));Assert.Equal("legacy",c.ModelName);
        Assert.Equal("https://example.invalid/v1/chat/completions",VisionService.Endpoint("https://example.invalid/v1/chat/completions/").AbsoluteUri);
        Assert.Equal("http://127.0.0.1:8000/v1/chat/completions",VisionService.Endpoint("http://127.0.0.1:8000/v1").AbsoluteUri);
        Assert.Throws<InvalidOperationException>(()=>VisionService.Endpoint("https://example.invalid/v1?key=secret"));
        Assert.Throws<InvalidOperationException>(()=>VisionService.Endpoint("https://user:pass@example.invalid/v1"));
        var body=new Dictionary<string,object>();VisionProviderPresets.ApplyRequestOptions(new LlmConfig{ProviderId="custom",BaseUrl=VisionProviderPresets.Find("deepseek").BaseUrl,ModelName="deepseek-flash",MaxOutputTokens=123},body);
        Assert.Equal(123,body["max_tokens"]);Assert.False(body.ContainsKey("thinking"));
        body.Clear();VisionProviderPresets.ApplyRequestOptions(c,body);Assert.Empty(body);
    }
    private sealed class MockHandler:HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> fn;
        public MockHandler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> fn)=>this.fn=fn;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>fn(request,token);
    }
    private static HttpResponseMessage Reply()=>new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{choices=new[]{new{message=new{content="{\"scene_type\":\"none\",\"messages\":[]}"}}}}),Encoding.UTF8,"application/json")};
}
