using System.Formats.Tar;
using System.IO.Compression;

namespace Dlss5Pilot;

// Trust only target names and SHA-256 digests from Pilot. Archive paths never become destinations.
internal static class EngineSetup
{
    const string Releases="https://github.com/";
    const string Alternate="MFG Unlocker/MFGUnlocker-v1.8.2.zip";
    const string AlternateHash="B8CD74E4AED75478E0A93E81E66C26FCB3E4EE22EA4533E3D95DF4B2F16C1A35";
    internal record Package(string Name,string Url,Dictionary<string,string> Files,bool Raw=false);
    internal static IEnumerable<Package> Sources(bool amd)
    {
        yield return new("PresentMon",Releases+"GameTechDev/PresentMon/releases/download/v2.6.1/PresentMon-2.6.1-x64.exe",
            new(){[RuntimePack.Monitor]=PresentCapture.Digest},true);
        if(amd)yield break;
        var catalog=Library.ReadCatalog(out var shaders);
        Package Group(string label,string url,string prefix,bool raw=false)=>new(label,url,
            catalog.Where(k=>k.Key.StartsWith(prefix,StringComparison.Ordinal)&&!k.Key.EndsWith("/ReShade.fxh"))
                .ToDictionary(),raw);
        yield return Group("F5",Releases+"janblade/OptiScaler-F5-DLSSNR-Multipass/releases/download/v0.1.43/v0.1.43-Optiscaler-F5.zip","Components/F5/");
        yield return Group("Feeder",Releases+"jlrouzies-fr/DLSS5-Feeder/releases/download/v2.0.0/DLSS5-Feeder-2.0.0.zip","Components/Feeder/");
        yield return Group("HSF",Releases+"Capt-Hunter/HSF/releases/download/v0.13/HSF-0.13.zip",Library.HsfDir);
        yield return Group("ShortFuse",Releases+"RankFTW/rhi-repo/releases/download/renodx-dlss-SF-26.1025.0009/renodx-dlss_SF_26.1025.0009.zip","ShortFuse DLSS5/");
        yield return Group("Lecram 10.8",Releases+"RankFTW/rhi-repo/releases/download/renodx-dlss5-10.8.0/renodx-dlss5_10.8.0.zip","Lecram DLSS5 NR/renodx-dlss5.addon64");
        yield return Group("Bridge",Releases+"NIGos/dlss5-bridge/releases/download/v1.4.12/dlss5-bridge.addon64","Packages/dlss5-bridge.addon64",true);
        yield return Group("MFG Unlock",Releases+"mavismmg/MFGAdaUnlock-RenoDx/releases/download/2.1.1/renodx-mfgunlock.addon64","Packages/renodx-mfgunlock.addon64",true);
        yield return Group("MFG x86",Releases+"mavismmg/MFGAdaUnlock-RenoDx/releases/download/2.1.1/mfgunlock-32bit.zip","Components/MFG32/");
        yield return new("MFG Unlocker",Releases+"dashdogy/MFG-Unlocker/releases/download/v1.8.2/MFGUnlocker-v1.8.2.zip",
            new(){[Alternate]=AlternateHash},true);
        yield return Group("OptiScaler NR",Releases+"jlrouzies-fr/OptiScaler-DLSSNR-PreSR-Multipass/releases/download/v0.8.93/OptiScaler-NR-v0.8.93.zip","Components/OptiHost/");
        yield return Group("dgVoodoo",Releases+"dege-diosg/dgVoodoo2/releases/download/v2.87.8/dgVoodoo2_87_8.zip","Components/dgVoodoo/");
        yield return Group("DXVK",Releases+"doitsujin/dxvk/releases/download/v3.2.1/dxvk-3.2.1.tar.gz","Components/dxvk-3.2.1/");
        yield return Group("LumeniteFX","https://codeload.github.com/lumenitefx/LumeniteFX/zip/d66d663231e62f05e7da8d5d0dabaea665b72564","Components/Lumenite/");
        if(shaders.Count>0)yield return new("iMMERSE","https://codeload.github.com/martymcmodding/iMMERSE/zip/f57d3afa1ebe5d1fd6152d4f6fb9a2e75bd1d1cb",shaders);
    }

    internal const string ChickenFile="Deep-Fried-Chicken-v7.0.1.7z",TurkeyFile="Stuffed-Turkey_v0.700.75.7z";
    internal static bool IsLocalArchive(string path)=>new[]{ChickenFile,TurkeyFile}.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase);

    internal static bool ValidAttachment(Uri url,string file)=>
        url.Scheme=="https"&&url.IsDefaultPort&&url.UserInfo==""&&url.Host=="cdn.discordapp.com"&&
        (file==TurkeyFile||file==ChickenFile)&&
        Regex.IsMatch(url.AbsolutePath,@"^/attachments/1543936250657120366/[0-9]+/"+Regex.Escape(file)+"$");

    internal static async Task ImportLink(Uri url,string name,string root)
    {
        if(!ValidAttachment(url,name))throw new InvalidDataException();
        using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false});
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
        response.EnsureSuccessStatusCode();
        var temp=Directory.CreateTempSubdirectory("Pilot-");
        var path=Local.In(temp.FullName,name);
        try
        {
            using(var stream=await response.Content.ReadAsStreamAsync(timeout.Token))
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
                Copy(stream,output,400L<<20,timeout.Token,true);
            ImportLocal(path,root,timeout.Token);
        }
        finally{File.Delete(path);temp.Delete();}
    }

    // Windows libarchive streams 7z contents into a transient ZIP. No archive paths are extracted.
    internal static void ImportLocal(string path,string root,CancellationToken token)
    {
        if(!IsLocalArchive(path))throw new InvalidDataException();
        bool turkey=Path.GetFileName(path).Equals(TurkeyFile,StringComparison.OrdinalIgnoreCase);
        using var original=File.OpenRead(path);
        if(original.Length>400L<<20||turkey&&Convert.ToHexString(SHA256.HashData(original))!="F02F428114A7F814FEC044625D2B32B8B0327A87AB433546DB471E2E28387F3A")
            throw new InvalidDataException();
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"tar.exe")){
            UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardInput=true,CreateNoWindow=true};
        foreach(string arg in new[]{"-cf","-","--format","zip","@"+Path.GetFullPath(path)})start.ArgumentList.Add(arg);
        using var file=new FileStream(Path.Combine(root,Guid.NewGuid()+".part"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,131072,FileOptions.DeleteOnClose);
        using var proc=Process.Start(start)??throw new IOException();
        proc.StandardInput.Close();
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        void Stop(){try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}}
        using var registration=deadline.Token.Register(Stop);
        try
        {
            Copy(proc.StandardOutput.BaseStream,file,500L<<20,deadline.Token);
            proc.WaitForExit();
            if(proc.ExitCode!=0)throw new InvalidDataException();
        }
        finally{Stop();}
        file.Position=0;
        Dictionary<string,string> files;
        if(turkey)
        {
            files=Library.ReadCatalog(out _).Where(k=>k.Key.StartsWith(Library.TurkeyDir,StringComparison.Ordinal)).ToDictionary();
            files.Add(Library.TurkeyDir+"README.txt","A13911FEFD327A7222ACD051B5F4EEF3A751B1B1CF26A5486DC59E4304EC3B83");
        }
        else
        {
            const string folder="Deep Fried Chicken v7.0.1/";
            using var archive=new ZipArchive(file,ZipArchiveMode.Read,true);
            var list=archive.Entries.FirstOrDefault(e=>e.Name=="dfc-payload.json"&&e.Length<65536)??throw new InvalidDataException();
            using var input=list.Open();
            using var data=new MemoryStream();
            Copy(input,data,65536,token);
            var bytes=data.ToArray();
            if(Convert.ToHexString(SHA256.HashData(bytes))!=Library.DfcManifest)throw new InvalidDataException();
            using var doc=JsonDocument.Parse(bytes);
            files=doc.RootElement.GetProperty("files").EnumerateObject().ToDictionary(e=>folder+"payload/"+e.Name,e=>e.Value.GetString()!);
            files.Add(folder+"LICENSE-Deep-Fried-Chicken.md","99AFC23A576BEEE9577F19E64F1FE9C4DC5CF8C7468A4D20C91BB4759190C6A8");
            files.Add(folder+"README.txt","A798BB33AA338F7369245D4D57D296AA3E67EA2AEE9592927C924B60654125C4");
            files.Add(folder+"payload/dfc-payload.json",Library.DfcManifest);
        }
        file.Position=0;
        Import(new(Path.GetFileName(path),"local.zip",files),file,root,token);
    }

    internal static async Task<string[]> Prepare(string root,bool amd,IProgress<string> progress,CancellationToken token)
    {
        List<string> failed=[];
        if(!amd)
        {
            foreach(var name in new[]{ChickenFile,TurkeyFile})
            {
                var path=Local.In(root,name);
                if(!File.Exists(path))continue;
                var marker=name==ChickenFile?"Deep Fried Chicken v7.0.1/payload/dfc-payload.json":Library.TurkeyDir+"README.txt";
                if(File.Exists(Local.In(root,marker)))continue;
                progress.Report(name);
                try{ImportLocal(path,root,token);}
                catch(Exception ex) when(ex is IOException or InvalidDataException or System.ComponentModel.Win32Exception or UnauthorizedAccessException){failed.Add(name);}
            }
        }
        using var client=new HttpClient{Timeout=Timeout.InfiniteTimeSpan};
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DLSS5-Pilot/1.5.7");
        foreach(var package in Sources(amd))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                if(package.Files.Count==0)throw new InvalidDataException();
                if(package.Files.Keys.All(k=>File.Exists(Local.In(root,k))))continue;
                progress.Report(package.Name);
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMinutes(10));
                using var file=new FileStream(Path.Combine(root,Guid.NewGuid()+".part"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,131072,FileOptions.DeleteOnClose);
                using var reply=await client.GetAsync(package.Url,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
                reply.EnsureSuccessStatusCode();
                if(reply.RequestMessage?.RequestUri?.Scheme!="https")throw new InvalidDataException();
                using var input=await reply.Content.ReadAsStreamAsync(timeout.Token);
                Copy(input,file,300L<<20,timeout.Token,true);
                file.Position=0;
                Import(package,file,root,timeout.Token);
            }
            catch(Exception ex) when(ex is IOException or HttpRequestException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException or NotSupportedException)
            {
                token.ThrowIfCancellationRequested();
                failed.Add(package.Name);
            }
        }
        return failed.ToArray();
    }

    static void Copy(Stream input,Stream output,long limit,CancellationToken token,bool network=false)
    {
        byte[] buffer=new byte[131072];
        int count;
        while((count=network?input.ReadAsync(buffer,token).AsTask().GetAwaiter().GetResult():input.Read(buffer))!=0)
        {
            token.ThrowIfCancellationRequested();
            if((limit-=count)<0)throw new InvalidDataException();
            output.Write(buffer,0,count);
        }
    }

    internal static void Import(Package package,Stream source,string root,CancellationToken token)
    {
        var missing=package.Files.Where(k=>!File.Exists(Local.In(root,k.Key))).ToDictionary();
        var pending=new List<(string tmp,string target)>();
        long remaining=600L<<20;
        void Take(string name,Stream input)
        {
            var keys=missing.Keys.Where(k=>package.Raw||Path.GetFileName(k).Equals(Path.GetFileName(name),StringComparison.OrdinalIgnoreCase)).ToArray();
            if(keys.Length==0)return;
            var tmp=Path.Combine(root,Guid.NewGuid()+".part");
            try
            {
                using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))Copy(input,output,remaining,token);
                remaining-=new FileInfo(tmp).Length;
                var hash=Local.Hash(tmp);
                var key=keys.FirstOrDefault(k=>missing[k]==hash);
                if(key==null)return;
                pending.Add((tmp,key));
                missing.Remove(key);
                tmp="";
            }
            finally{if(tmp!="")File.Delete(tmp);}
        }
        try
        {
            if(package.Raw)Take("",source);
            else if(package.Url.EndsWith(".tar.gz"))
            {
                using var gzip=new GZipStream(source,CompressionMode.Decompress,true);
                using var tar=new TarReader(gzip);
                while(tar.GetNextEntry() is {} entry)
                {
                    token.ThrowIfCancellationRequested();
                    if(entry.EntryType==TarEntryType.RegularFile&&entry.DataStream!=null)Take(entry.Name,entry.DataStream);
                }
            }
            else
            {
                using var zip=new ZipArchive(source,ZipArchiveMode.Read,true);
                foreach(var entry in zip.Entries)
                {
                    token.ThrowIfCancellationRequested();
                    if(entry.Name=="")continue;
                    using var input=entry.Open();
                    Take(entry.Name,input);
                }
            }
            if(missing.Count!=0)throw new InvalidDataException(missing.Keys.First());
            foreach(var (tmp,key) in pending.OrderBy(x=>x.target.EndsWith("dfc-payload.json")||x.target==Library.TurkeyDir+"README.txt"))
            {
                var target=Local.In(root,key);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(tmp,target,false);
            }
        }
        finally{foreach(var (tmp,_) in pending)if(File.Exists(tmp))File.Delete(tmp);}
    }
}
