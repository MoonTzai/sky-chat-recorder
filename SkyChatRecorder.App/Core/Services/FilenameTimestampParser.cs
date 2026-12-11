using SkyChatRecorder.Core.Models;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace SkyChatRecorder.Core.Services;
public static class FilenameTimestampParser
{
    public static (DateTimeOffset Time,long Suffix,string Source) Parse(string path)
    {
        var m=Regex.Match(Path.GetFileNameWithoutExtension(path),@"^(\d{4}-\d{2}-\d{2}-\d{2}-\d{2}-\d{2})(?:_(\d+))?$",RegexOptions.CultureInvariant);
        if(m.Success && DateTime.TryParseExact(m.Groups[1].Value,"yyyy-MM-dd-HH-mm-ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)
           && !TimeZoneInfo.Local.IsInvalidTime(d) && (!m.Groups[2].Success || long.TryParse(m.Groups[2].Value,out _)))
        {
            long.TryParse(m.Groups[2].Value,out long suffix);
            return(new DateTimeOffset(d,TimeZoneInfo.Local.GetUtcOffset(d)),suffix,"filename");
        }
        return(new DateTimeOffset(File.GetLastWriteTimeUtc(path),TimeSpan.Zero),0,"file_mtime");
    }
    public static string HashFile(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();}
    public static ImportedImage Inspect(string path){var p=Parse(path);return new(Path.GetFullPath(path),HashFile(path),p.Time,p.Suffix,p.Source);}
}
