using Xunit;
using System.Text.Json;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
public class VisionJsonParserTests
{
    [Theory]
    [InlineData("")]
    [InlineData("fence")]
    [InlineData("prefix")]
    public void PreservesTextAndEscapes(string kind)
    {
        string text="ば/ぱ ✨🫶🏻🌸\n\\\"引用\" {x}";
        string raw=JsonSerializer.Serialize(new{scene_type="chat_history",messages=new[]{new{speaker="other",text,confidence="high"}}});
        raw=kind switch{"fence"=>"```json\n"+raw+"\n```","prefix"=>"识图结果如下："+raw+" 以上。",_=>raw};
        var v=VisionService.ParseVisionResponse(raw);Assert.Equal("chat_history",v.SceneType);var e=Assert.Single(v.Messages);
        Assert.Equal(text,e.Text);Assert.Equal(SpeakerRole.Other,e.Speaker);
    }
    [Fact] public void NoneIsDistinctFromInvalid()
    {
        Assert.Empty(VisionService.ParseVisionResponse("{\"scene_type\":\"none\",\"messages\":[]}").Messages);
        Assert.ThrowsAny<Exception>(()=>VisionService.ParseVisionResponse("not json"));
        Assert.ThrowsAny<Exception>(()=>VisionService.ParseVisionResponse("{\"scene_type\":\"unknown\",\"messages\":[]}"));
        Assert.ThrowsAny<Exception>(()=>VisionService.ParseVisionResponse("{\"scene_type\":\"none\",\"messages\":[],\"scene_type\":\"none\"}"));
        Assert.ThrowsAny<Exception>(()=>VisionService.ParseVisionResponse("{\"scene_type\":\"chat_history\",\"messages\":[]}"));
    }
}
