namespace SkyChatRecorder.Core.Models;

/// <summary>A user-visible speaker identity, independent of the OCR protocol's three roles.</summary>
public sealed record SpeakerChoice(SpeakerRole Role,string? CustomName=null)
{
    public string Label=>Role switch{SpeakerRole.Me=>"我",SpeakerRole.Other=>"对方",SpeakerRole.Custom=>CustomName??"自定义",_=>"未标注"};
    public override string ToString()=>Label;
    public static SpeakerChoice Of(ChatEntry entry)=>new(entry.Speaker,entry.Speaker==SpeakerRole.Custom?entry.CustomSpeakerName:null);
    public bool Matches(ChatEntry entry)=>Equals(Of(entry));
}
public static class SpeakerCatalog
{
    public const int MaxCustom=5;
    private static readonly string[] Reserved={"我","对方","未标注","全部","自定义"};
    public static IReadOnlyList<SpeakerChoice> Choices(IEnumerable<string>? names)=>new[]{
        new SpeakerChoice(SpeakerRole.Unknown),new SpeakerChoice(SpeakerRole.Me),new SpeakerChoice(SpeakerRole.Other)}
        .Concat((names??Array.Empty<string>()).Select(n=>new SpeakerChoice(SpeakerRole.Custom,n))).ToArray();

    public static string ValidateName(string? name)
    {
        var trimmed=(name??"").Trim();
        if(trimmed.Length==0||trimmed.Length>24||trimmed.Any(c=>char.IsControl(c)||c=='['||c==']')||
           Reserved.Contains(trimmed,StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("发言方名称需为 1–24 个字符，不能与默认标签重复，也不能含方括号或控制字符。");
        return trimmed;
    }
    public static void ValidateNewName(IReadOnlyList<string> names,string name,string? except=null)
    {
        if(names.Any(n=>!string.Equals(n,except,StringComparison.Ordinal)&&string.Equals(n,name,StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("已有同名发言方。");
    }
    public static bool IsValidChoice(IReadOnlyList<string> names,SpeakerChoice choice)=>choice.Role switch
    {
        SpeakerRole.Unknown or SpeakerRole.Me or SpeakerRole.Other=>choice.CustomName==null,
        SpeakerRole.Custom=>choice.CustomName!=null&&names.Contains(choice.CustomName,StringComparer.Ordinal),
        _=>false
    };
}
