using Xunit;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
public class DeduplicationServiceTests
{
    private static readonly DateTimeOffset T=new(2026,12,10,12,0,0,TimeSpan.Zero);
    private static ChatEntry[] Batch(long seq,string scene,string[] texts,SpeakerRole role=SpeakerRole.Unknown,int seconds=0)
    {var id=Guid.NewGuid().ToString("N");return texts.Select((s,i)=>new ChatEntry{BatchId=id,ObservedAt=T.AddSeconds(seconds),CaptureSequence=seq,MessageIndex=i,Source=EntrySource.Ocr,SceneType=scene,Speaker=role,OriginalText=s,Text=s}).ToArray();}
    [Fact] public void HistoryOverlapOnlyFoldsPrefix()
    {
        var first=Batch(1,"chat_history",new[]{"A","B","C","D"});var second=Batch(2,"chat_history",new[]{"C","D","E","F"});
        var all=first.Concat(second).ToArray();DeduplicationService.RecomputeSoftDuplicates(all);
        Assert.Equal(8,all.Length);Assert.Equal(new[]{"C","D"},all.Where(x=>x.IsCollapsedDuplicate).Select(x=>x.Text));
        Assert.Equal(first[2].Id,second[0].DuplicateOfEntryId);
    }
    [Fact] public void RepeatedPhraseInSameBatchSurvives()
    {
        var first=Batch(1,"chat_history",new[]{"A","B","ありがとう！"});var second=Batch(2,"chat_history",new[]{"B","ありがとう！","ありがとう！"});
        DeduplicationService.RecomputeSoftDuplicates(first.Concat(second).ToArray());
        Assert.True(second[0].IsCollapsedDuplicate);Assert.True(second[1].IsCollapsedDuplicate);Assert.False(second[2].IsCollapsedDuplicate);
    }
    [Fact] public void OppositeSpeakerNeverMatches()
    {
        var a=Batch(1,"floating_bubbles",new[]{"ありがとう！🌸"},SpeakerRole.Other);
        var b=Batch(2,"floating_bubbles",new[]{"ありがとう！🌸"},SpeakerRole.Me,5);
        var c=Batch(3,"floating_bubbles",new[]{"ありがとう！🌸"},SpeakerRole.Me,6);
        var d=Batch(4,"floating_bubbles",new[]{"ありがとう！🌸"},SpeakerRole.Me,30);
        DeduplicationService.RecomputeSoftDuplicates(a.Concat(b).Concat(c).Concat(d).ToArray());
        Assert.False(b[0].IsCollapsedDuplicate);Assert.True(c[0].IsCollapsedDuplicate);Assert.False(d[0].IsCollapsedDuplicate);
        c[0].UserPinned=true;c[0].Text="ありがとう！🌸（确认）";DeduplicationService.RecomputeSoftDuplicates(a.Concat(b).Concat(c).Concat(d).ToArray());
        Assert.False(c[0].IsCollapsedDuplicate);Assert.Equal("ありがとう！🌸",c[0].OriginalText);
    }
    [Fact] public void RuneSimilarityAndNfkc()
    {
        Assert.Equal(1,DeduplicationService.Similarity("ＡＢＣ！","abc!"));
        Assert.Equal(0,DeduplicationService.Similarity("ば","ぱ"));
        Assert.Equal(.75,DeduplicationService.Similarity("✨🫶🏻🌸","✨🫶🏻🌷"),8);
        Assert.Equal(1,DeduplicationService.Similarity("ば　ぱ","ば ぱ"));
    }
    [Fact] public void OnePriorBubbleCannotConsumeTwoNewObservations()
    {
        var a=Batch(1,"floating_bubbles",new[]{"同一条"},SpeakerRole.Other);
        var b=Batch(2,"floating_bubbles",new[]{"同一条","同一条"},SpeakerRole.Other,1);
        DeduplicationService.RecomputeSoftDuplicates(a.Concat(b).ToArray());
        Assert.Single(b,x=>x.IsCollapsedDuplicate);Assert.Single(b,x=>!x.IsCollapsedDuplicate);
    }
    [Fact] public void ManualAndClipboardNeverFold()
    {
        var a=Batch(1,"chat_history",new[]{"同文"});var b=Batch(2,"chat_history",new[]{"同文"});b[0].Source=EntrySource.Clipboard;
        var c=Batch(3,"chat_history",new[]{"同文"});c[0].Source=EntrySource.Manual;
        DeduplicationService.RecomputeSoftDuplicates(a.Concat(b).Concat(c).ToArray());
        Assert.All(b.Concat(c),e=>Assert.False(e.IsCollapsedDuplicate));
    }
}
