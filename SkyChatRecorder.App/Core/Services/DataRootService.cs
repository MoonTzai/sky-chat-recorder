using System.Security.Cryptography;
namespace SkyChatRecorder.Core.Services;
public sealed class DataRootService:IDisposable
{
    public string Root {get;}
    public string InstanceName {get;}
    private readonly Mutex mutex;
    public bool IsOwner {get;}
    public DataRootService(string? testRoot=null)
    {
        string portable=testRoot??Path.Combine(AppContext.BaseDirectory,"data");
        Root=TryWritable(portable)?portable:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SkyChatRecorder");
        if(!TryWritable(Root))throw new IOException("无法写入数据目录。");
        string normalized=Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();
        InstanceName= "SkyChatRecorder_"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        mutex=new Mutex(false,@"Global\"+InstanceName);
        try{IsOwner=mutex.WaitOne(0);}catch(AbandonedMutexException){IsOwner=true;}
    }
    private static bool TryWritable(string path)
    {
        try {Directory.CreateDirectory(path);string p=Path.Combine(path,".write-"+Guid.NewGuid().ToString("N"));
        using(var f=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.WriteByte(1);f.Flush(true);}File.Delete(p);return true;}
        catch{return false;}
    }
    public void Dispose(){if(IsOwner)mutex.ReleaseMutex();mutex.Dispose();}
}
