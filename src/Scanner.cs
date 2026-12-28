global using System.IO;
global using System.Net.Http;
global using System.Text;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Diagnostics;
global using System.Security.Cryptography;
global using System.Globalization;
using System.Reflection.PortableExecutable;
using System.Buffers.Binary;

namespace Dlss5Pilot;

enum Engine { OptiScaler, ShortFuse, Lecram, Chicken, Turkey, HsfOnly, Paid15, Paid16, Amd }
enum Api { Unknown, DX9, DX10, DX11, DX12, Vulkan, OpenGL }
record Report(string Name, string Exe, Api Api, string Engine, string Verdict, string Note,
    string AC, string Known, bool UsesDlss, bool GameFG, string Build, string Features="", string Mods="",string Slug="",
    bool Unlock=false,bool Unlocker=false);
record Game(string Exe, bool X64, Api Api, bool Dlss, bool Fg, string Block, Report[] Reports, string Source)
{
    public Api[] ReportApis => Reports.Select(r=>r.Api).Where(a=>a!=Api.Unknown && Enum.IsDefined(a)).Distinct().ToArray();
    public bool ReLimiter {get;init;}
    public string? XboxPackage {get;init;}
    public bool RelatedReport {get;init;}
    public bool OffersFg(Api selected)=>X64&&selected is Api.DX11 or Api.DX12 or Api.Vulkan&&
        ((Fg&&Api==selected)||Reports.Any(r=>r.Api==selected&&r.GameFG));
    public string? WarpPath {get;init;}
    public string Folder => Path.GetDirectoryName(Exe)!;
    public string FileName => Path.GetFileName(Exe);
    public string Name => Reports.FirstOrDefault()?.Name ?? Path.GetFileNameWithoutExtension(Exe);
}
static class Local
{
    public static string Root = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    public static string Lib => Path.Combine(Testing.Scratch??Root, "required");
    internal static void PrepareLibrary(string root)
    {
        string current=In(root,"required"), legacy=In(root,"required files");
        Directory.CreateDirectory(current);
        if(!Directory.Exists(legacy))return;
        var names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Deep Fried Chicken v7.0.1"]="DFC",
            ["Stuffed Turkey v0.0700.75"]="Turkey",
            ["Lecram Paid DLSS5 NR v15"]="Lecram15",
            ["Lecram Paid DLSS5 NR v16"]="Lecram16",
            ["Lecram DLSS5 NR"]="Lecram",
            ["ShortFuse DLSS5"]="ShortFuse",
            ["NVIDIA 310.9.16"]="NVIDIA",
            ["HSF v0.13"]="HSF",
            ["MFG Unlocker"]="MFG",
        };
        // Release ZIPs pre-create engine folders and populate shared dependencies.
        // Keep non-empty engine packages intact, including each paid host.
        static void UpgradeItem(string source,string target,bool shared)
        {
            if(File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint)||File.Exists(target))return;
            if(!Directory.Exists(source))
            {
                if(!Directory.Exists(target))File.Move(source,target);
                return;
            }
            if(!Directory.Exists(target)){Directory.Move(source,target);return;}
            if(!shared&&Directory.EnumerateFileSystemEntries(target).Any())return;
            foreach(var child in Directory.GetFileSystemEntries(source))
                UpgradeItem(child,In(target,Path.GetFileName(child)),shared);
            if(!Directory.EnumerateFileSystemEntries(source).Any())Directory.Delete(source);
        }
        foreach(var path in Directory.GetFileSystemEntries(legacy))
        {
            string name=Path.GetFileName(path);
            if(!names.ContainsKey(name)&&name is not ("AMD" or "Components" or "Packages" or "Runtimes" or "PresentMon")&&
                !Regex.IsMatch(name,@"^(?:nvngx_[\w.]+\.dll|ReShade_Setup_[\w.]+\.exe|.+\.(zip|7z))$",RegexOptions.IgnoreCase))continue;
            string folder=names.GetValueOrDefault(name,name);
            UpgradeItem(path,In(current,folder),folder is "Components" or "Runtimes" or "NVIDIA");
        }
        if(!Directory.EnumerateFileSystemEntries(legacy).Any())Directory.Delete(legacy);
    }
    public static string Data => Path.Combine(Root, "data");
    public static string State => Path.Combine(Testing.Scratch??Root, "profiles");
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public static string Hash(string file)
    {
        using var input = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(input));
    }
    public static string Id(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToUpperInvariant())))[..20];
    public static string In(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains(':') ||
            relative.Split('/','\\').Any(p => p is "" or "." or ".." || p.EndsWith('.') || p.EndsWith(' ')))
            throw new IOException(Ui.Get("Scanner.InvalidPathInPackageOr") + relative);
        string path = Path.GetFullPath(relative, root);
        if (!path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException(Ui.Get("Scanner.PathLeavesTheSelectedDirectory"));
        for (string? cur = path; cur != null; cur = Path.GetDirectoryName(cur))
        {
            if ((File.Exists(cur) || Directory.Exists(cur)) && File.GetAttributes(cur).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException(Ui.Get("Scanner.ThisLocationIsALink") + cur);
            if (cur.Equals(root,StringComparison.OrdinalIgnoreCase)) break;
        }
        return path;
    }
    public static void Save(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { File.WriteAllText(tmp, text); File.Move(tmp,file,true); }
        finally { if(File.Exists(tmp))File.Delete(tmp); }
    }
}

class Compatibility
{
    const string Url="https://dlss5-compat.pages.dev/assets/data.json";
    public static string Cache => Path.Combine(Local.Data,"compatibility.json");
    Report[] entries = [];
    public int Count => entries.Length;
    static Report[] Parse(string json)
    {
        using var doc=JsonDocument.Parse(json);
        static string S(JsonElement obj,string key) => obj.TryGetProperty(key,out var prop) ? prop.ToString() : "";
        var list=new List<Report>();
        foreach(var row in doc.RootElement.GetProperty("rows").EnumerateArray())
        {
            string exe=S(row,"exe"); if(exe.Length==0)continue;
            Enum.TryParse<Api>(S(row,"api"), true, out var api);
            var v=row.GetProperty("verdict");
            string known="";
            if(row.TryGetProperty("known",out var k) && k.ValueKind==JsonValueKind.Array && k.GetArrayLength()>0) known=k[0].ToString();
            bool dlss=false, fg=false,unlock=false,unlocker=false;
            List<string> features=[],mods=[];
            if(row.TryGetProperty("mods",out var modList)&&modList.ValueKind==JsonValueKind.Array)
                foreach(var m in modList.EnumerateArray())
                    if(m.ValueKind==JsonValueKind.Array&&m.GetArrayLength()>=3&&m[2].ToString()=="ok")
                    {
                        string name=m[0].ToString().Trim();
                        unlock|=name.Equals("MFG Unlock",StringComparison.OrdinalIgnoreCase);
                        unlocker|=name.Equals("MFG Unlocker",StringComparison.OrdinalIgnoreCase);
                        mods.Add((name+" "+m[1]).Trim());
                    }
            if(row.TryGetProperty("inputs",out var inputs) && inputs.ValueKind==JsonValueKind.Array)
                foreach(var a in inputs.EnumerateArray())
                {
                    if(a.ValueKind!=JsonValueKind.Array || a.GetArrayLength()<4)continue;
                    features.Add($"{a[0]}  ·  {a[1]}   {a[3]}");
                    if(a[1].ToString()!="Yes")continue;
                    if(a[0].ToString()=="DLSS call")dlss=true;
                    if(a[0].ToString()=="Frame gen" && a[3].ToString().Contains("game's own",StringComparison.OrdinalIgnoreCase))fg=true;
                }
            string ac=S(row,"ac");
            if(ac=="" && S(row,"acKernel")=="True")ac="Kernel anti-cheat";
            list.Add(new(S(row,"name"),exe,api,S(row,"engine"),S(v,"text"),S(v,"note"),ac,known,dlss,fg,S(row,"build"),string.Join("\n",features),string.Join("\n",mods),S(row,"slug"),unlock,unlocker));
        }
        if(list.Count<5) throw new InvalidDataException(Ui.Get("Scanner.CompatibilityDataWasIncomplete"));
        return list.ToArray();
    }
    public void Load()
    {
        try { entries=Parse(File.ReadAllText(Cache)); }
        catch(Exception ex) when(ex is IOException or JsonException or InvalidOperationException or KeyNotFoundException or InvalidDataException) { entries=[]; }
    }
    public async Task Refresh()
    {
        using var client=new HttpClient {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=12_000_000};
        string json=await client.GetStringAsync(Url);
        var next=Parse(json);
        Local.Save(Cache,json);
        entries=next;
    }
    public Report[] Match(string name) => entries.Where(r=>r.Exe.Equals(name,StringComparison.OrdinalIgnoreCase)).ToArray();
}

static partial class Scanner
{
    static readonly EnumerationOptions Shallow=new() {IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
    static string[] Folders(string p)
    {
        try{return Directory.GetDirectories(p,"*",Shallow);}
        catch(IOException){return [];}
    }
    public static string Locate(string target)
    {
        var path=Path.GetFullPath(target.Trim().Trim('"'));
        if(path.Split('\\','/').Contains("WindowsApps",StringComparer.OrdinalIgnoreCase))
            throw new IOException(Ui.Get("Scanner.UseXboxFolderAndSelect"));
        if(Directory.Exists(path) && File.Exists(Path.Combine(path,"Content","MicrosoftGame.config")))
            path=Path.Combine(path,"Content");
        var dir=Directory.Exists(path)?path:Path.GetDirectoryName(path)!;
        if(!Directory.Exists(dir))throw new IOException(Ui.Get("Scanner.ChooseAnInstalledGameS"));
        if(File.Exists(path) && (path.Contains(@"\Binaries\",StringComparison.OrdinalIgnoreCase) || path.Contains("-Shipping.",StringComparison.OrdinalIgnoreCase)))return path;
        var shipping=new List<string>();
        foreach(var folder in Folders(dir).Prepend(dir).Take(100))
        {
            if(Path.GetFileName(folder).Equals("Engine",StringComparison.OrdinalIgnoreCase))continue;
            foreach(var sub in new[]{@"Binaries\Win64",@"Binaries\WinGDK"})
            {
                var bin=Path.Combine(folder,sub);
                if(Directory.Exists(bin))
                    shipping.AddRange(Directory.GetFiles(bin,"*-Shipping.exe",Shallow).Where(x=>!x.Contains("CrashReport",StringComparison.OrdinalIgnoreCase)));
            }
        }
        if(shipping.Count==1 && (Directory.Exists(path) ||
           (Path.GetFileName(path).Equals("GameLaunchHelper.exe",StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(dir,"MicrosoftGame.config"))) ||
           Path.GetFileName(shipping[0]).StartsWith(Path.GetFileNameWithoutExtension(path),StringComparison.OrdinalIgnoreCase)))return shipping[0];
        if(Directory.Exists(path))
        {
            var files=Directory.GetFiles(path,"*.exe",Shallow).Where(x=>!Regex.IsMatch(Path.GetFileName(x),"setup|unins|crashreport|launcher",RegexOptions.IgnoreCase)).ToArray();
            if(files.Length==1)return files[0];
            throw new IOException(Ui.Get("Scanner.DropTheGameSActual"));
        }
        return path;
    }
    // Xbox can deny read access to a shipping EXE while allowing normal access
    // to package metadata and loose files. Do not open the EXE in this route.
    static string? XboxIdentity(string exe)
    {
        var bin=new FileInfo(exe).Directory!;
        if(!bin.Name.Equals("WinGDK",StringComparison.OrdinalIgnoreCase) ||
           !bin.Parent!.Name.Equals("Binaries",StringComparison.OrdinalIgnoreCase) ||
           !exe.EndsWith("-WinGDK-Shipping.exe",StringComparison.OrdinalIgnoreCase) ||
           bin.Parent.Parent?.Parent is not {} content)return null;
        var config=Path.Combine(content.FullName,"MicrosoftGame.config");
        if(!File.Exists(config))return null;
        static System.Xml.Linq.XElement Identity(string path)
        {
            using var reader=System.Xml.XmlReader.Create(path,new System.Xml.XmlReaderSettings{
                XmlResolver=null,DtdProcessing=System.Xml.DtdProcessing.Prohibit,MaxCharactersInDocument=2_000_000});
            return System.Xml.Linq.XDocument.Load(reader).Root!.Elements().Single(x=>x.Name.LocalName=="Identity");
        }
        var game=Identity(config);
        var app=Identity(Path.Combine(content.FullName,"AppxManifest.xml"));
        string? id=(string?)app.Attribute("Name");
        if(string.IsNullOrWhiteSpace(id)||id!=(string?)game.Attribute("Name")||
           (string?)app.Attribute("Publisher")!=(string?)game.Attribute("Publisher")||
           !string.Equals((string?)app.Attribute("ProcessorArchitecture"),"x64",StringComparison.OrdinalIgnoreCase))
            throw new IOException(Ui.Get("Scanner.CannotConfirmAMatchingX64"));
        return id+" "+(string?)app.Attribute("Version");
    }
    public static (bool x64, HashSet<string> imports) ReadPe(string exe)
    {
        using var f=File.OpenRead(exe);
        using var pe=new PEReader(f);
        var headers=pe.PEHeaders;
        if(headers.PEHeader==null || !headers.IsExe || headers.IsDll || headers.CoffHeader.Machine is not (Machine.Amd64 or Machine.I386))
            throw new InvalidDataException(Ui.Get("Scanner.SelectAWindowsX86Or"));
        var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Table(DirectoryEntry d,int stride,int off)
        {
            if(d.RelativeVirtualAddress==0)return;
            var block=pe.GetSectionData(d.RelativeVirtualAddress);
            for(int i=0;i<Math.Min(block.Length,Math.Min(d.Size,2048*stride))-stride+1;i+=stride)
            {
                int rva=block.GetReader(i+off,4).ReadInt32();
                if(rva<=0)break;
                var s=pe.GetSectionData(rva);
                var bytes=s.GetContent(0,Math.Min(220,s.Length)).AsSpan();
                int end=bytes.IndexOf((byte)0);
                if(end>0)set.Add(Encoding.ASCII.GetString(bytes[..end]));
            }
        }
        Table(headers.PEHeader.ImportTableDirectory,20,12);
        Table(headers.PEHeader.DelayImportTableDirectory,32,4);
        return(headers.CoffHeader.Machine==Machine.Amd64,set);
    }
    public static Game Analyze(string input, Compatibility db,bool radeon=false)
    {
        string exe=Locate(input),dir=Path.GetDirectoryName(exe)!,name=Path.GetFileName(exe);
        if(!File.Exists(exe)||!name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new IOException(Ui.Get("Scanner.TheSelectedExecutableCouldNot"));
        if(Path.GetPathRoot(exe)==dir || exe.StartsWith(@"\\") || new[]{Environment.SystemDirectory,Environment.GetFolderPath(Environment.SpecialFolder.Windows),Local.Root}
            .Any(x=>x.Length>0 && exe.StartsWith(x+@"\",StringComparison.OrdinalIgnoreCase)) && !Testing.IsFixture(exe))
            throw new IOException(Ui.Get("Scanner.ChooseALocalGameOutside"));
        var xbox=XboxIdentity(exe);
        bool x64=true;
        var imports=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(xbox==null)
        {
            try{(x64,imports)=ReadPe(exe);}
            catch(UnauthorizedAccessException){throw new IOException(Ui.Get("Scanner.WindowsDeniedAccessToThe"));}
        }
        bool subGdk=xbox!=null && name.Equals("Subnautica2-WinGDK-Shipping.exe",StringComparison.OrdinalIgnoreCase);
        var reports=db.Match(name);
        bool related=subGdk&&reports.Length==0;
        if(related)reports=db.Match("Subnautica2-Win64-Shipping.exe");
        string block=reports.FirstOrDefault(r=>r.AC.Length>0)?.AC??"";
        // Keep anti-cheat restrictions on every GPU. Community engine reports cannot select a Radeon API.
        if(radeon)reports=[];
        if(Regex.IsMatch(name,@"^(cod|cod22|cod23|cod24|cod25|cod26|sp26-cod|modernwarfare4?|warzone|bootstrapper|valorant.*|FortniteClient.*|cs2|RainbowSix.*|r5apex.*|GTA5_Enhanced_BE|GTAOnline|destiny2|Overwatch|TslGame|eldenring|start_protected_game)\.exe$",RegexOptions.IgnoreCase) ||
            Regex.IsMatch(exe,@"[\\/]Call of Duty(?:[® ]|[\\/])",RegexOptions.IgnoreCase))block=Ui.Get("Scanner.ProtectedTitle");
        if(Regex.IsMatch(name,@"^(victory|gta6|gtavi)\.exe$",RegexOptions.IgnoreCase))block=Ui.Get("Scanner.UnverifiedPCRelease");
        var all=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool limiter=false;
        string? warp=null;
        var dirs=new Queue<(string path,int depth)>();
        dirs.Enqueue((dir,0));
        var parents=new DirectoryInfo(dir);
        if(parents.Parent?.Name.Equals("Binaries",StringComparison.OrdinalIgnoreCase)==true && parents.Parent.Parent is {} project)
        {
            dirs.Enqueue((project.FullName,0));
            if(project.Parent!=null)dirs.Enqueue((project.Parent.FullName,0));
        }
        else if(Regex.IsMatch(parents.Name,"^(win64|win32|x64|x86|bin|retail|game)$",RegexOptions.IgnoreCase) && parents.Parent is {} parent)
            dirs.Enqueue((parent.FullName,0));
        var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var watch=Stopwatch.StartNew();
        while(dirs.TryDequeue(out var node) && visited.Count<220 && watch.ElapsedMilliseconds<1200)
        {
            if(!visited.Add(node.path))continue;
            foreach(var entry in Directory.EnumerateFileSystemEntries(node.path,"*",Shallow).Take(2000))
            {
                string n=Path.GetFileName(entry);
                if(Regex.IsMatch(n,@"^(easyanticheat|start_protected_game|battleye|beservice|beclient|ricochet|vgk\.sys|ace-base|xigncode|eac_launcher|equ8|anticheatexpert|eaanticheat|faceitclient|anticheat|sldriver|gameguard|wellbia|uncheater)",RegexOptions.IgnoreCase))
                    block=Ui.Get("Scanner.AntiCheatDetected")+n;
                if(n.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))all.Add(n);
                if(n.Equals("nvngx_latewarp.dll",StringComparison.OrdinalIgnoreCase))warp=entry;
                limiter|=n.StartsWith("ReLimiter",StringComparison.OrdinalIgnoreCase);
                if(node.depth<8 && Regex.IsMatch(n,@"^(?:plugins|dlss.*|streamline.*|ng[xv].*|nvidia.*|binaries|win64|win32|wingdk|x64|x86|thirdparty|runtime|bin|redist|engine|graphics|vendor|.*_Data|x86_64|sl|render.*|upscal.*|amd|intel|gfx|d3d12)$",RegexOptions.IgnoreCase)
                    && Directory.Exists(entry))dirs.Enqueue((entry,node.depth+1));
            }
        }
        var apis=new List<Api>();
        foreach(var (api,mod) in new[]{(Api.DX12,"d3d12.dll"),(Api.DX11,"d3d11.dll"),(Api.Vulkan,"vulkan-1.dll"),(Api.DX10,"d3d10.dll"),(Api.DX10,"d3d10_1.dll"),(Api.DX9,"d3d9.dll"),(Api.OpenGL,"opengl32.dll")})
            if(imports.Contains(mod)&&!apis.Contains(api))apis.Add(api);
        var unique=reports.Select(x=>x.Api).Distinct().ToArray();
        Api detected=apis.Count==1?apis[0]:unique.Length==1?unique[0]:Api.Unknown;
        string source=apis.Count==1?Ui.Get("Scanner.PEImports"):unique.Length==1?Ui.Get("Scanner.CommunityReport"):Ui.Get("Scanner.SelectAPI");
        if(detected==Api.Unknown && apis.Count==0 && all.Contains("D3D12Core.dll")){detected=Api.DX12;source=Ui.Get("Scanner.Runtime");}
        if(subGdk||name.Equals("Subnautica2-Win64-Shipping.exe",StringComparison.OrdinalIgnoreCase)){detected=Api.DX12;source="Subnautica 2";}
        var allowed=reports.Select(r=>r.Api).Where(a=>a!=Api.Unknown&&Enum.IsDefined(a)).Distinct().ToArray();
        if(allowed.Length>0&&!allowed.Contains(detected)){detected=allowed.Length==1?allowed[0]:Api.Unknown;source=Ui.Get("Scanner.ReportedAPIs");}
        bool dlss=all.Contains("nvngx_dlss.dll")||all.Contains("sl.dlss.dll")||(!related&&reports.Any(x=>x.UsesDlss));
        bool fg=all.Contains("nvngx_dlssg.dll")||all.Contains("sl.dlss_g.dll")||(!related&&reports.Any(x=>x.GameFG));
        return new(exe,x64,detected,dlss,fg,block,reports,xbox==null?source:Ui.Get("Scanner.XboxManifestWinGDKX64"))
            {ReLimiter=limiter,WarpPath=warp,XboxPackage=xbox,RelatedReport=related&&reports.Length>0};
    }
}
