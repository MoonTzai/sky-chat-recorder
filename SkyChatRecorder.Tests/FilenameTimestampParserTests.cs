using Xunit;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
public class FilenameTimestampParserTests
{
    [Fact] public void StandardSameSecondSuffixOrder()
    {
        var a=FilenameTimestampParser.Parse("2026-12-10-20-15-08.png");
        var b=FilenameTimestampParser.Parse("2026-12-10-20-15-08_01.png");var c=FilenameTimestampParser.Parse("2026-12-10-20-15-08_02.png");
        Assert.Equal("filename",a.Source);Assert.Equal(a.Time,b.Time);Assert.Equal(b.Time,c.Time);Assert.Equal(0,a.Suffix);Assert.Equal(1,b.Suffix);Assert.Equal(2,c.Suffix);
    }
    [Theory][InlineData("2026-02-30-20-15-08.png")][InlineData("unknown.jpg")][InlineData("prefix-2026-12-10-20-15-08.png")]
    public void InvalidFallsBack(string name)
    {
        using var r=new TestRoot();var p=Path.Combine(r.Path,name);File.WriteAllText(p,"x");File.SetLastWriteTimeUtc(p,new DateTime(2026,1,2,3,4,5,DateTimeKind.Utc));
        var v=FilenameTimestampParser.Parse(p);Assert.Equal("file_mtime",v.Source);Assert.Equal(File.GetLastWriteTimeUtc(p),v.Time.UtcDateTime);
    }
}
