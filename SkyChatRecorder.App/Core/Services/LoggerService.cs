namespace SkyChatRecorder.Core.Services;
public sealed class LoggerService
{
    private readonly string dir;private readonly object sync=new();
    public LoggerService(string root){dir=Path.Combine(root,"logs");}
    // Call only with fixed operation codes, never exception messages or user content.
    public void Event(string code)
    {
        try{lock(sync){Directory.CreateDirectory(dir);var p=Path.Combine(dir,$"app-{DateTime.Now:yyyy-MM-dd}.log");
            if(File.Exists(p)&&new FileInfo(p).Length>1024*1024)File.Delete(p);
            File.AppendAllText(p,$"{DateTimeOffset.Now:O} {code}\n");
            foreach(var f in Directory.EnumerateFiles(dir,"app-*.log").OrderByDescending(File.GetLastWriteTimeUtc).Skip(14))File.Delete(f);}}
        catch{}
    }
}
