using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;

namespace Dlss5Pilot;

internal static partial class RuntimePack
{
    record Pin(long Length,string Hash);
    static readonly Dictionary<string,Pin> pins=ReadPins();
    static Dictionary<string,Pin> ReadPins()
    {
        using var data=typeof(RuntimePack).Assembly.GetManifestResourceStream("Pilot.runtimes.json");
        return data==null?[]:JsonSerializer.Deserialize<Dictionary<string,Pin>>(data)??throw new InvalidDataException();
    }
    internal static bool External=>pins.Count!=0;
    internal static string Version=>typeof(RuntimePack).Assembly.GetName().Version!.ToString(3);
    internal static string ArchiveName=>$"DLSS5-Pilot-v{Version}-win-x64.zip";

    internal static string[] Missing(string root,int series,bool models=false)
    {
        if(!models&&series is not (20 or 30 or 40 or 50))return [];
        return pins.Keys.Where(name=>(models?name==Official:series==50||name!=Official)&&
            !File.Exists(Local.In(root,name))).ToArray();
    }

    // Look beside the app and one level above (the usual Extract All layout).
    // Only pinned entries are eligible. Never replace a user's existing files.
    internal static void Recover(string root,string[] missing,string app,CancellationToken token)
    {
        if(missing.Length==0)return;
        foreach(var folder in new[]{app,Directory.GetParent(app)?.FullName})
        {
            if(folder==null)continue;
            var path=Path.Combine(folder,ArchiveName);
            if(!File.Exists(path))continue;
            try
            {
                using var local=ZipFile.OpenRead(path);
                Restore(local,root,missing,token);
                return;
            }
            catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                token.ThrowIfCancellationRequested();
            }
        }
        var url=$"https://github.com/itsdinkd/DLSS5-Pilot/releases/download/v{Version}/{ArchiveName}";
        using var remote=new ReleaseStream(url,token);
        using var archive=new ZipArchive(remote,ZipArchiveMode.Read);
        Restore(archive,root,missing,token);
    }

    internal static void Restore(ZipArchive archive,string root,string[] missing,CancellationToken token)
    {
        foreach(var name in missing)
        {
            token.ThrowIfCancellationRequested();
            var pin=pins[name];
            string target=Local.In(root,name);
            if(File.Exists(target))continue;
            var entry=archive.GetEntry("required/"+name);
            if(entry==null||entry.Length!=pin.Length||entry.CompressedLength>pin.Length+65536)
                throw new InvalidDataException(name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var temp=target+"."+Guid.NewGuid().ToString("N")+".part";
            try
            {
                using(var input=entry.Open())
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
                {
                    byte[] block=new byte[131072];
                    int count;
                    while((count=input.Read(block))>0)
                    {
                        token.ThrowIfCancellationRequested();
                        if(output.Length+count>pin.Length)throw new InvalidDataException(name);
                        output.Write(block,0,count);
                    }
                    if(output.Length!=pin.Length)throw new InvalidDataException(name);
                }
                if(Local.Hash(temp)!=pin.Hash)throw new InvalidDataException(name);
                File.Move(temp,target,false);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}

// ZipArchive seeks to the directory at the end, then to just the requested entries.
// Reject servers that ignore Range rather than fetching the entire release.
internal sealed class ReleaseStream(string url,CancellationToken token):Stream
{
    readonly HttpClient client=new(){Timeout=TimeSpan.FromMinutes(3)};
    readonly byte[] window=new byte[4<<20];
    Uri location=new(url);
    long length,offset;
    int buffered;
    public override bool CanRead=>true;
    public override bool CanSeek=>true;
    public override bool CanWrite=>false;
    public override long Position{get;set;}
    public override long Length
    {
        get
        {
            if(length==0)Fetch(0,0);
            return length;
        }
    }

    void Fetch(long first,long last)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,location);
        request.Headers.UserAgent.ParseAdd("DLSS5-Pilot/"+RuntimePack.Version);
        request.Headers.Range=new RangeHeaderValue(first,last);
        using var response=client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).GetAwaiter().GetResult();
        var span=response.Content.Headers.ContentRange;
        if(response.StatusCode!=HttpStatusCode.PartialContent||response.RequestMessage?.RequestUri?.Scheme!="https"||
           span?.Length is not long total||total is <=0 or >2147483648||length!=0&&total!=length||
           span.From is not long start||span.To is not long end||end<start||end>=total||
           start!=first||end!=last||end-start>=window.Length)
            throw new InvalidDataException();
        location=response.RequestMessage.RequestUri;
        length=total;
        offset=start;
        buffered=(int)(end-start+1);
        using var stream=response.Content.ReadAsStream(token);
        stream.ReadExactlyAsync(window.AsMemory(0,buffered),token).AsTask().GetAwaiter().GetResult();
    }

    public override int Read(byte[] buffer,int index,int count)
    {
        token.ThrowIfCancellationRequested();
        if(Position>=Length||count==0)return 0;
        if(Position<offset||Position>=offset+buffered)
        {
            // Include the entire central directory in the first backwards seek.
            long first=Position>=length-65536?Math.Max(0,length-65536):Position;
            Fetch(first,Math.Min(length-1,first+window.Length-1));
        }
        int skip=(int)(Position-offset);
        int take=Math.Min(count,buffered-skip);
        Array.Copy(window,skip,buffer,index,take);
        Position+=take;
        return take;
    }

    public override long Seek(long value,SeekOrigin origin)
    {
        long next=checked(value+(origin switch{SeekOrigin.Begin=>0,SeekOrigin.Current=>Position,SeekOrigin.End=>Length,_=>throw new ArgumentException()}));
        if(next<0)throw new IOException();
        return Position=next;
    }
    protected override void Dispose(bool disposing){if(disposing)client.Dispose();base.Dispose(disposing);}
    public override void Flush(){}
    public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    public override void SetLength(long value)=>throw new NotSupportedException();
}
