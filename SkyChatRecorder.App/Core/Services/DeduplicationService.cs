using SkyChatRecorder.Core.Models;
using System.Text.RegularExpressions;
namespace SkyChatRecorder.Core.Services;
public static class DeduplicationService
{
    public static IOrderedEnumerable<ChatEntry> Ordered(IEnumerable<ChatEntry> entries)=>entries.OrderBy(e=>e.ObservedAt).ThenBy(e=>e.CaptureSequence).ThenBy(e=>e.MessageIndex).ThenBy(e=>e.Id,StringComparer.Ordinal);
    public static string Normalize(string s)
    {
        var n=Regex.Replace(s.Normalize(NormalizationForm.FormKC).Trim(),@"\s+"," ");
        return string.Concat(n.Select(c=>c is >= 'A' and <= 'Z'?(char)(c+32):c));
    }
    public static double Similarity(string a,string b)
    {
        var x=Normalize(a).EnumerateRunes().ToArray(); var y=Normalize(b).EnumerateRunes().ToArray();
        if(x.Length==0 && y.Length==0)return 1;
        var p=Enumerable.Range(0,y.Length+1).ToArray(); var q=new int[y.Length+1];
        for(int i=1;i<=x.Length;i++){q[0]=i;for(int j=1;j<=y.Length;j++)q[j]=Math.Min(Math.Min(p[j]+1,q[j-1]+1),p[j-1]+(x[i-1]==y[j-1]?0:1));(p,q)=(q,p);}
        return 1d-(double)p[y.Length]/Math.Max(x.Length,y.Length);
    }
    private static bool Match(ChatEntry a,ChatEntry b,int shortLen,double threshold)
    {
        if(a.Speaker!=SpeakerRole.Unknown&&b.Speaker!=SpeakerRole.Unknown&&!SpeakerChoice.Of(a).Equals(SpeakerChoice.Of(b)))return false;
        var x=Normalize(a.Text);var y=Normalize(b.Text);
        if(x==y)return true;
        if(Math.Min(x.EnumerateRunes().Count(),y.EnumerateRunes().Count())<=shortLen)return false;
        // Bound quadratic fuzzy comparison, exact match above still available.
        if(x.Length>2048||y.Length>2048)return false;
        return Similarity(x,y)>=threshold;
    }
    private static void Fold(ChatEntry e,ChatEntry target)
    {
        if(e.UserPinned)return;
        e.IsCollapsedDuplicate=true;e.DuplicateOfEntryId=target.Id;
    }
    public static void RecomputeSoftDuplicates(IReadOnlyList<ChatEntry> entries)
    {
        foreach(var e in entries){e.IsCollapsedDuplicate=false;e.DuplicateOfEntryId=null;}
        var history=new List<ChatEntry>();var bubbles=new List<ChatEntry>();
        foreach(var group in Ordered(entries.Where(e=>e.Status==EntryStatus.Done && e.Source==EntrySource.Ocr)).GroupBy(e=>e.BatchId))
        {
            var batch=group.ToArray();if(batch.Length==0)continue;
            if(batch[0].SceneType=="chat_history")
            {
                var tail=history.TakeLast(30).ToArray();int overlap=0;
                for(int k=Math.Min(tail.Length,batch.Length);k>0;k--)
                {
                    bool ok=true;
                    for(int i=0;i<k;i++)if(!Match(tail[tail.Length-k+i],batch[i],2,.85)){ok=false;break;}
                    if(ok){overlap=k;break;}
                }
                for(int i=0;i<overlap;i++)Fold(batch[i],tail[tail.Length-overlap+i]);
                history.AddRange(batch.Where(e=>!e.IsCollapsedDuplicate));
            }
            else if(batch[0].SceneType=="floating_bubbles")
            {
                var seen=bubbles.Where(e=>Math.Abs((batch[0].ObservedAt-e.ObservedAt).TotalSeconds)<=15).ToArray();
                var used=new HashSet<string>(StringComparer.Ordinal);
                foreach(var e in batch){if(e.UserPinned)continue;var found=seen.LastOrDefault(x=>!used.Contains(x.Id)&&Match(x,e,3,.88));if(found!=null){Fold(e,found);used.Add(found.Id);}}
                bubbles.RemoveAll(e=>(batch[0].ObservedAt-e.ObservedAt).TotalSeconds>15);
                bubbles.AddRange(batch.Where(e=>!e.IsCollapsedDuplicate));
            }
        }
    }
}
