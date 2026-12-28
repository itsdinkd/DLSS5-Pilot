using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Dlss5Pilot;

internal record GpuDevice(string Name,bool Amd=false,int Rdna=0)
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Display
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string? device,int index,ref Display display,int flags);

    // Match model-tools/gpu-ids.txt in v0.1.2m1. Never send a PCI identifier off the machine.
    internal static int Family(string id)=>Regex.Match(id,@"VEN_1002&DEV_([0-9A-F]{4})",RegexOptions.IgnoreCase).Groups[1].Value.ToUpperInvariant() switch
    {
        "7550" or "7551" or "7590"=>4,
        "7448" or "7449" or "744A" or "744B" or "744C" or "745E" or "7460" or "7461" or "7470" or "747E" or
        "73F0" or "7480" or "7481" or "7483" or "7487" or "7489" or "748B" or "7499" or "749F" or
        "15BF" or "15C8" or "1900" or "1901" or "1902" or "150E" or "1586" or "1114"=>3,
        _=>0
    };
    static readonly Lazy<GpuDevice> detected=new(Detect);
    internal static GpuDevice Current=>detected.Value;
    static GpuDevice Detect()
    {
        var gpu=MainWindow.Gpu();
        if(MainWindow.Series(gpu)>0)return new(gpu);
        GpuDevice? best=null;
        for(int i=0;i<64;i++)
        {
            Display d=new(){Size=Marshal.SizeOf<Display>()};
            if(!EnumDisplayDevices(null,i,ref d,0))break;
            if(MainWindow.Series(d.Name)>0)return new(d.Name);
            if(!d.Id.Contains("VEN_1002",StringComparison.OrdinalIgnoreCase))continue;
            int family=Family(d.Id);
            if(best==null||family>best.Rdna)best=new(d.Name,true,family);
        }
        return best??new(gpu);
    }
}

internal record RadeonTuning(bool Reno=true,bool Silver=false,int Passes=1,int Scale=100,int Strength=100)
{
    // The original AMD window used RenoDX, Small, one full-resolution pass.
    internal string Profile=>this==new RadeonTuning()?Radeon.Release:
        $"{Radeon.Release}|{Reno}|{Silver}|{Passes}|{Scale}|{Strength}";

    internal string Configure(string template)
    {
        if(Passes is <1 or >3 || Scale is <33 or >100 || Strength is <0 or >100)
            throw new InvalidDataException(Ui.Get("Radeon.Invalid"));
        var ini=new Ini(template);
        ini.Set("Network","Model",Path.GetFileNameWithoutExtension(Silver?Radeon.Silver:Radeon.Small));
        ini.Set("RenoDX","Enabled",Reno?1:0);
        ini.Set("RenoDX","NRPasses",Passes);
        ini.Set("RenoDX","NRResolutionScale",Scale/100m);
        ini.Set("RenoDX","NRIntensity",Strength/100m);
        ini.Set("DlssNr","Passes",Passes);
        ini.Set("DlssNr","WorkingScale",Scale/100m);
        ini.Set("DlssNr","Intensity",Strength/100m);
        return ini.ToString();
    }
}

internal static class Radeon
{
    internal const string Release="0.1.2m1";
    internal const string Small="CC_SMALL_FP8.bin",Silver="CC_SILVER_AARDWOLD.bin";
    internal static string Root=>Local.In(Local.Lib,"AMD/"+Release);
    internal static string Archive(bool x64)=>"DLSSNR-AMD-Vulkan-Windows-"+Release+"-preview-"+(x64?"x86_64":"i686")+".zip";
    internal static string Digest(bool x64)=>x64?
        "5A8CD329AF8E59797B8A0521CEBC46E337980E4CB7300F9AD4B174B2006F77DB":
        "FBD6906EA6C39DAD72AE9D582A858FDE79A1B68074DB5F0122257C6D86DF96E8";
    internal static string ModelHash(string name)=>name==Small?
        "7E966E2639DBEC6596AA0BAC3B8761137D2C40CA8CB4ACA30DF7CA10043C6E33":
        "2B41C888CF4155B8958C665BA64018AB0BD25C85FC71A2B6DB86D0D04D1F7FBD";
    internal static bool ModelsReady()=>new[]{Small,Silver}.All(n=>File.Exists(Local.In(Root,n))&&Local.Hash(Local.In(Root,n))==ModelHash(n));
    internal static bool Supported(Game game,Api api,int rdna)=>rdna is 3 or 4 && game.Block=="" &&
        (api is Api.DX9 or Api.DX10 or Api.DX11 or Api.Vulkan || api==Api.DX12&&game.X64) &&
        (game.ReportApis.Length==0||game.ReportApis.Contains(api));

    internal static async Task Download(bool x64)
    {
        Directory.CreateDirectory(Root);
        string file=Local.In(Root,Archive(x64));
        if(File.Exists(file))return;
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".part";
        try
        {
            using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(12)};
            using var reply=await http.GetAsync("https://github.com/TheAutomatic/DLSSNR-AMD/releases/download/v"+Release+"/"+Archive(x64),HttpCompletionOption.ResponseHeadersRead);
            reply.EnsureSuccessStatusCode();
            var expected=x64?292131946:103389477;
            if(reply.Content.Headers.ContentLength is long len&&len!=expected)throw new InvalidDataException();
            using var timer=new CancellationTokenSource(TimeSpan.FromMinutes(12));
            await using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                using var input=await reply.Content.ReadAsStreamAsync(timer.Token);
                var buffer=new byte[131072];
                int read;
                while((read=await input.ReadAsync(buffer,timer.Token))!=0)
                {
                    if(output.Length+read>expected)throw new InvalidDataException();
                    await output.WriteAsync(buffer.AsMemory(0,read),timer.Token);
                }
            }
            if(Local.Hash(tmp)!=Digest(x64))throw new InvalidDataException(Ui.Get("Radeon.Invalid"));
            File.Move(tmp,file);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static ZipArchive Open(bool x64)
    {
        var file=File.OpenRead(Local.In(Root,Archive(x64)));
        try
        {
            if(Convert.ToHexString(SHA256.HashData(file))!=Digest(x64))throw new InvalidDataException(Ui.Get("Radeon.Invalid"));
            file.Position=0;
            return new ZipArchive(file,ZipArchiveMode.Read);
        }
        catch{file.Dispose();throw;}
    }
    // Only the upstream, pinned data reader runs. Never launch its installer against the game.
    internal static void PrepareModels(bool x64,string source)
    {
        if(Local.Hash(source)!=Library.OfficialNR)throw new InvalidDataException(Ui.Get("Radeon.Source"));
        using var zip=Open(x64);
        var work=Local.In(Root,"prepare-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var tool=Path.Combine(work,"dlssnr_extract_model.exe");
        zip.GetEntry("model-tools/dlssnr_extract_model.exe")!.ExtractToFile(tool);
        var start=new ProcessStartInfo(tool){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=work};
        start.ArgumentList.Add(source);start.ArgumentList.Add(work);
        using var proc=Process.Start(start)??throw new IOException();
        if(!proc.WaitForExit(180000)){proc.Kill();throw new TimeoutException();}
        if(proc.ExitCode!=0)throw new IOException(Ui.Get("Radeon.Invalid"));
        foreach(var n in new[]{Small,Silver})
        {
            var file=Local.In(work,n);
            if(Local.Hash(file)!=ModelHash(n))throw new InvalidDataException(Ui.Get("Radeon.Invalid"));
            var target=Local.In(Root,n);
            if(!File.Exists(target))File.Move(file,target);
            else if(Local.Hash(target)==ModelHash(n))File.Delete(file);
            else throw new IOException(Ui.Get("Radeon.Invalid"));
        }
        File.Delete(tool);
        if(!Directory.EnumerateFileSystemEntries(work).Any())Directory.Delete(work);
    }
}

partial class Plan
{
    internal static Plan ForRadeon(Game game,Api api,int family,RadeonTuning tuning)
    {
        var plan=new Plan(new(game,Engine.Amd,api,false,false,false,false,2,tuning.Strength,tuning.Scale,tuning.Passes,false,Series:0,RadeonSetup:tuning),null);
        if(!Radeon.Supported(game,api,family)||Install.Read(game.Exe)!=null)
            throw new IOException(Ui.Get("Radeon.Unsupported"));
        using var zip=Radeon.Open(game.X64);
        foreach(var a in RadeonFiles(zip,game.X64,api,family,tuning))plan.Add(a);
        foreach(var name in new[]{Radeon.Small,Radeon.Silver})
        {
            string path=Local.In(Radeon.Root,name);
            if(!File.Exists(path)||Local.Hash(path)!=Radeon.ModelHash(name))throw new IOException(Ui.Get("Radeon.Invalid"));
            plan.Add(new("dlssnr-amd/"+name,Path.GetRelativePath(Local.Lib,path),Radeon.ModelHash(name),new FileInfo(path).Length));
        }
        plan.Instructions=Ui.Get("Radeon.Play");
        plan.Modules.Add(Ui.Get("Radeon.Engine",Radeon.Release,Ui.Get(tuning.Reno?"Radeon.Reno":"Radeon.Classic")));
        plan.Modules.Add(Ui.Get(tuning.Silver?"Radeon.Silver":"Radeon.Small"));
        plan.Modules.Add(Ui.Get("Radeon.Tuning",Ui.Get(tuning.Passes==1?"MainWindow.1Pass":"MainWindow."+tuning.Passes+"Passes"),tuning.Scale,tuning.Strength));
        plan.CheckConflicts();
        return plan;
    }

    internal static IEnumerable<Asset> RadeonFiles(ZipArchive zip,bool x64,Api api,int family,RadeonTuning? tuning=null)
    {
        bool layer=api is Api.DX9 or Api.Vulkan;
        string bits=x64?"64":"32";
        var folder=Local.In(Radeon.Root,bits);
        foreach(var e in zip.Entries)
        {
            string n=e.FullName;
            if(e.Name.Length==0)continue;
            string? target=null;
            if(n.StartsWith("dlssnr-amd/",StringComparison.Ordinal))
            {
                // The standard networks use their packaged kernels. Optimized variants need separate delta weights.
                if(n.Contains("_OPTIMIZED",StringComparison.OrdinalIgnoreCase))continue;
                if(family==4&&n.StartsWith("dlssnr-amd/aco/rdna3/"))continue;
                target=n;
            }
            else if(n.StartsWith("reshade/"))
            {
                var sub=n[8..];
                if(sub=="ReShadePreset-d3d9.ini"){if(api==Api.DX9)target="ReShadePreset.ini";}
                else if(sub=="ReShadePreset.ini"&&api==Api.DX9)continue;
                else if(sub.StartsWith("vk-override/")){if(layer&&e.Name=="ReShade"+bits+".json")target=sub;}
                else if(sub=="ReShade"+bits+".dll")target=layer?sub:"dxgi.dll";
                else if(!sub.EndsWith(".dll")&&(!sub.Contains(".addon")||sub=="dlssnr_amd.addon"+bits))target=sub;
            }
            else if(layer&&n=="vulkan/vulkan-1.dll")target=e.Name;
            else if(api==Api.DX9&&n is "dxvk/d3d9.dll" or "dxvk/dxgi.dll")target=e.Name;
            else if(n is "NOTICE" or "LICENSE" or "vulkan/Vulkan-Loader-LICENSE.txt" or "dxvk/LICENSE.txt")target="dlssnr-amd/notices/"+n;
            if(target==null)continue;
            var file=Local.In(folder,n);
            using var stream=e.Open();
            string hash=Convert.ToHexString(SHA256.HashData(stream));
            if(!File.Exists(file))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                e.ExtractToFile(file);
            }
            if(Local.Hash(file)!=hash)throw new InvalidDataException(Ui.Get("Radeon.Invalid"));
            yield return new(target,Path.GetRelativePath(Local.Lib,file),hash,e.Length);
        }
        using var reader=new StreamReader(zip.GetEntry("ini/dlssnr-amd-addon.ini")!.Open());
        var ini=(tuning??new()).Configure(reader.ReadToEnd());
        yield return Asset.Text("dlssnr-amd.ini",ini);
        yield return Asset.Text("dlssnr-amd/dlssnr-amd.default.ini",ini);
    }
}
