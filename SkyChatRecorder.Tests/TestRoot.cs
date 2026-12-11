using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;
namespace SkyChatRecorder.Tests;
internal sealed class TestRoot:IDisposable
{
    public string Path {get;}=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"SkyChatRecorderTests-"+Guid.NewGuid().ToString("N"));
    public TestRoot()=>Directory.CreateDirectory(Path);
    public ImportedImage Image(string name,DateTimeOffset at)
    {
        string p=System.IO.Path.Combine(Path,name);File.WriteAllBytes(p,new byte[]{1,2,3,(byte)name.Length});
        return new(p,FilenameTimestampParser.HashFile(p),at,0,"filename");
    }
    public void Dispose(){try{Directory.Delete(Path,true);}catch{}}
}
