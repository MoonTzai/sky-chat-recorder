namespace SkyChatRecorder.Core.Services;
public static class AtomicJson
{
    public static readonly JsonSerializerOptions Options=new(){WriteIndented=true,PropertyNameCaseInsensitive=true,Converters={new JsonStringEnumConverter()}};
    public static T Read<T>(string path)=>JsonSerializer.Deserialize<T>(File.ReadAllText(path),Options)??throw new InvalidDataException("Invalid JSON document.");
    public static void Write<T>(string path,T value,bool preserveBackup=false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {JsonSerializer.Serialize(f,value,Options);f.Flush(true);}
            if(File.Exists(path))File.Replace(tmp,path,preserveBackup?null:path+".bak",true);
            else File.Move(tmp,path,false);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
