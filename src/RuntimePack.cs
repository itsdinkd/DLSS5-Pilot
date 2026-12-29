using System.IO.Compression;

namespace Dlss5Pilot;

internal static partial class RuntimePack
{
    internal const string Official="Runtimes/Pilot/RTX50/nvngx_dlssnr.dll";
    internal const string Community="Runtimes/Pilot/RTX20-40/nvngx_dlssnr.dll";
    const string Url="https://github.com/janblade/dlssnr-runtimes/releases/download/310.9.16/nvngx_dlssnr_310.9.16-shortfuse.zip";
    const string ArchiveHash="4D0966C87676312B6468CC513EC7EE28618BE068104FD97AF9FE58CA663A8437";
    const long ArchiveSize=198205592;

    internal const string Monitor="PresentMon/PresentMon-2.6.1-x64.exe";
    internal static bool Bundled=>typeof(RuntimePack).Assembly.GetManifestResourceNames().Contains("Pilot.runtime.zip");
    internal static bool Offline=>typeof(RuntimePack).Assembly.GetManifestResourceNames().Contains("Pilot.offline.zip");

    internal static void PrepareOffline(bool amd,string root)
    {
        using var resource=typeof(RuntimePack).Assembly.GetManifestResourceStream("Pilot.offline.zip");
        if(resource==null)return;
        using var archive=new ZipArchive(resource,ZipArchiveMode.Read);
        foreach(var entry in archive.Entries)
        {
            var name=entry.FullName;
            if(amd&&name!=Monitor)continue;
            if(name.Contains("paid",StringComparison.OrdinalIgnoreCase)||name.Contains("nr-host",StringComparison.OrdinalIgnoreCase)
                ||name.Contains("latewarp",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            var file=Local.In(root,name);
            if(!File.Exists(file))Extract(entry,file);
        }
    }

    // Private offline builds can still carry an embedded source. Public builds read the verified file in required/.
    internal static void PrepareModels(bool x64,string work)
    {
        if(!Bundled)
        {
            Radeon.PrepareModels(x64,Local.In(Local.Lib,Official));
            return;
        }
        using var resource=typeof(RuntimePack).Assembly.GetManifestResourceStream("Pilot.runtime.zip")??throw new InvalidDataException();
        using var archive=new ZipArchive(resource,ZipArchiveMode.Read);
        string source=Local.In(work,Library.NR);
        Directory.CreateDirectory(work);
        try
        {
            Extract(archive.GetEntry(Official)??throw new InvalidDataException(),source,Library.OfficialNR);
            Radeon.PrepareModels(x64,source);
        }
        finally
        {
            File.Delete(source);
            Directory.Delete(work,false);
        }
    }

    // Prepare private packs synchronously. Public recovery runs after the window opens.
    internal static bool Prepare(int series,string root)
    {
        if(series is not (20 or 30 or 40 or 50))return false;
        using var resource=typeof(RuntimePack).Assembly.GetManifestResourceStream("Pilot.runtime.zip");
        if(resource==null)return External&&series!=50;
        using var archive=new ZipArchive(resource,ZipArchiveMode.Read);
        foreach(var entry in archive.Entries)
        {
            if(entry.FullName==(series==50?Community:Official))continue;
            Extract(entry,Local.In(root,entry.FullName));
        }
        return series!=50&&archive.GetEntry(Community)==null;
    }

    static void Extract(ZipArchiveEntry entry,string destination,string? expected=null)
    {
        if(File.Exists(destination))
        {
            if(expected!=null&&Local.Hash(destination)!=expected)throw new InvalidDataException();
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var tmp=destination+"."+Guid.NewGuid().ToString("N")+".part";
        try
        {
            entry.ExtractToFile(tmp,false);
            if(new FileInfo(tmp).Length!=entry.Length||expected!=null&&Local.Hash(tmp)!=expected)
                throw new InvalidDataException(entry.FullName);
            File.Move(tmp,destination,false);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }

    internal static async Task DownloadCommunity(string root,CancellationToken token)
    {
        var path=Local.In(root,Community);
        if(File.Exists(path))throw new IOException();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var client=new HttpClient{Timeout=Timeout.InfiniteTimeSpan};
        using var response=await client.GetAsync(Url,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        if(response.RequestMessage?.RequestUri?.Scheme!="https"||
            response.Content.Headers.ContentLength is long size&&size!=ArchiveSize)throw new InvalidDataException();
        using var input=await response.Content.ReadAsStreamAsync(token);
        using var temp=new FileStream(path+"."+Guid.NewGuid().ToString("N")+".part",
            FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,81920,FileOptions.DeleteOnClose);
        byte[] buffer=new byte[81920];
        int count;
        while((count=await input.ReadAsync(buffer,token))!=0)
        {
            if(temp.Length+count>ArchiveSize)throw new InvalidDataException();
            temp.Write(buffer,0,count);
        }
        token.ThrowIfCancellationRequested();
        InstallCommunity(temp,root);
    }

    internal static void InstallCommunity(Stream input,string root)
    {
        input.Position=0;
        if(input.Length!=ArchiveSize||Convert.ToHexString(SHA256.HashData(input))!=ArchiveHash)
            throw new InvalidDataException();
        input.Position=0;
        using var archive=new ZipArchive(input,ZipArchiveMode.Read,true);
        if(archive.Entries.Count!=1||archive.GetEntry(Library.NR) is not {Length:276162560} dll)
            throw new InvalidDataException();
        Extract(dll,Local.In(root,Community),Library.CompatNR);
    }
}
