using System.Threading.Channels;

sealed class DebugLog : IDisposable
{
    readonly Channel<string> lines=Channel.CreateBounded<string>(512);
    readonly Task writer;
    readonly long limit;
    public string Folder {get;}
    public volatile string Error;
    public DebugLog(string folder,long limit=2*1024*1024)
    {
        Folder=folder;
        this.limit=limit;
        writer=Task.Run(WriteLoop);
        Add(Program.Title+" started");
    }
    public void Add(string text)=>lines.Writer.TryWrite($"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} {text.ReplaceLineEndings(" ")}");
    async Task WriteLoop()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string path=Path.Combine(Folder,"CitizenFFB.log");
            await foreach(string line in lines.Reader.ReadAllAsync())
            {
                if(File.Exists(path) && new FileInfo(path).Length>=limit)
                    File.Move(path,Path.Combine(Folder,"CitizenFFB.previous.log"),true);
                await File.AppendAllTextAsync(path,line+Environment.NewLine);
            }
        }
        catch(Exception ex) { Error=ex.GetType().Name; lines.Writer.TryComplete(); }
    }
    public void Dispose()
    {
        lines.Writer.TryComplete();
        writer.Wait(2000);
    }
    public static void Check()
    {
        var dir=Directory.CreateTempSubdirectory("CitizenFFB-");
        using(var log=new DebugLog(dir.FullName,1)) log.Add("sample\nentry");
        string current=Path.Combine(dir.FullName,"CitizenFFB.log");
        string prior=Path.Combine(dir.FullName,"CitizenFFB.previous.log");
        if(!File.ReadAllText(current).Contains("sample entry") || !File.ReadAllText(prior).Contains(Program.Title))
            throw new Exception("Log rotation failed");
        File.Delete(current);
        File.Delete(prior);
        dir.Delete();
        Console.WriteLine("Debug log writing, flush and rotation passed");
    }
}
