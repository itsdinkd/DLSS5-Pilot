using System.IO.Compression;

namespace Dlss5Pilot;

// All destinations are relative to a single game directory. No archive-controlled paths.
record Asset(string Target,string Source,string Hash,long Size,byte[]? Bytes=null)
{
    public static Asset Content(string target, string source, byte[] bytes) =>
        new(target,source,Convert.ToHexString(SHA256.HashData(bytes)),bytes.Length,bytes);
    public static Asset Text(string target,string value) =>
        Content(target,"Generated settings",Encoding.UTF8.GetBytes(value.ReplaceLineEndings("\r\n")));
    public void Write(string destination)
    {
        if(Bytes!=null)File.WriteAllBytes(destination,Bytes);
        else File.Copy(Local.In(Local.Lib,Source),destination,false);
        if(Local.Hash(destination)!=Hash)throw new IOException(Ui.Get("Packages.FileVerificationFailed")+Source);
    }
}

class Library
{
    public readonly Dictionary<string,string> Hashes;
    public const string NR="nvngx_dlssnr.dll", SDK="NVIDIA/", C="Components/";
    public const string HsfDir="HSF/official/", TurkeyDir="Turkey/";
    public const string OfficialNR="2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F";
    public const string CompatNR="CDFA6C1EC784867182164C7836F324F087B5C9F374D0C9FE46F54999FEABF3ED";
    public bool Launchpad;
    readonly Dictionary<string,string> nrFiles=new(StringComparer.Ordinal);
    readonly Dictionary<string,string> runtimeFiles=new(StringComparer.OrdinalIgnoreCase);
    public string? WarpRuntime=>runtimeFiles.GetValueOrDefault(Plan.WarpDll);
    public readonly PaidLibrary Paid=Testing.Scratch==null?new():Testing.PaidFixtures();
    public string? ChickenPath;
    public const string DfcManifest="BACF853E489549832968ACD42A9F30126025FE94BE1ED34D2B57158D4809CDC6";
    public string? DfcRoot;
    public bool Dfc7 => DfcRoot!=null;
    public Asset[] ChickenFiles=[];
    public string ChickenError="";
    internal static Dictionary<string,string> ReadCatalog(out Dictionary<string,string> shadersCatalog)
    {
        var file=Path.Combine(Local.Data,"components.json");
        if(Local.Hash(file)!="ED5A2A3D431B0A89E08D945D055E204A0E9CF703F16EE87A01A6EB45E57FC6C9")
            throw new IOException(Ui.Get("Packages.TheBuiltInLibraryManifest"));
        var hashes=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(file))!;
        string options=Path.Combine(Local.Data,"options.json");
        if(Local.Hash(options)!="49A25A30FEDC7973CB205C9518913875B4EBD9A994A62E8C03B0557431E1F914")
            throw new IOException(Ui.Get("Packages.TheOptionalPackageListChanged"));
        foreach(var a in JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(options))!)hashes.Add(a.Key,a.Value);
        if(hashes[NR]!=CompatNR)throw new IOException(Ui.Get("Packages.TheRTX4090RuntimeDoes"));
        string shaders=Path.Combine(Local.Data,"launchpad.json");
        shadersCatalog=File.Exists(shaders)&&Local.Hash(shaders)=="98B561BC4AAECB44397DD63415F6F13818B2CFEA6C69AD9924ACD8E77E479605"
            ?JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(shaders))!:[];
        return hashes;
    }
    public Library()
    {
        Hashes=ReadCatalog(out var manifest);
        if(Testing.Scratch!=null)Testing.UseFreeFixtures(Hashes);
        if(manifest.Count>0)
        {
            Launchpad=manifest.All(kv=>File.Exists(Local.In(Local.Lib,kv.Key)));
            if(Launchpad)foreach(var kv in manifest)Hashes.Add(kv.Key,kv.Value);
        }
        string drop=Path.Combine(Local.Lib,"Runtimes");
        if(Directory.Exists(drop))
        {
            var opt=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=6,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
            foreach(var path in Directory.EnumerateFiles(drop,"*.dll",opt).Order(StringComparer.OrdinalIgnoreCase))
            {
                var name=Path.GetFileName(path);
                if(name.Equals(Plan.WarpDll,StringComparison.OrdinalIgnoreCase)){if(Testing.Scratch==null)runtimeFiles.TryAdd(Plan.WarpDll,path);continue;}
                if(!name.StartsWith("nvngx_",StringComparison.OrdinalIgnoreCase)&&!name.StartsWith("sl.",StringComparison.OrdinalIgnoreCase))continue;
                if(name.Equals(NR,StringComparison.OrdinalIgnoreCase))
                {
                    var nr=Local.Hash(path);
                    if(nr is OfficialNR or CompatNR)nrFiles.TryAdd(nr,Path.GetRelativePath(Local.Lib,path));
                    continue;
                }
                var keys=Hashes.Keys.Where(k=>Path.GetFileName(k).Equals(name,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(keys.Length==0)continue;
                var hash=Local.Hash(path);
                foreach(var key in keys)
                    if(Hashes[key]==hash)
                    {
                        if(runtimeFiles.TryAdd(key,Path.GetRelativePath(Local.Lib,path)))Hashes[key]=hash;
                    }
            }
        }
        if(File.Exists(Path.Combine(Local.Lib,NR)) && nrFiles.Count<2)
        {
            var nr=Local.Hash(Path.Combine(Local.Lib,NR));
            if(nr is OfficialNR or CompatNR)nrFiles.TryAdd(nr,NR);
        }
        DiscoverChicken();
    }
    internal void RefreshShaders()
    {
        if(Launchpad)return;
        ReadCatalog(out var shaders);
        if(shaders.Count==0||!shaders.Keys.All(k=>File.Exists(Local.In(Local.Lib,k))))return;
        foreach(var item in shaders)Hashes.TryAdd(item.Key,item.Value);
        Launchpad=true;
    }
    internal bool HasCommunity=>nrFiles.ContainsKey(CompatNR);
    internal void OfficialReady()
    {
        if(Local.Hash(Local.In(Local.Lib,RuntimePack.Official))==OfficialNR)
            nrFiles.TryAdd(OfficialNR,RuntimePack.Official);
    }
    internal void CommunityReady()=>nrFiles.TryAdd(CompatNR,RuntimePack.Community);
    internal Asset Neural(int series,string? target)
    {
        var pin=series==50?OfficialNR:CompatNR;
        if(series is not (20 or 30 or 40 or 50)||!nrFiles.TryGetValue(pin,out var file))
            throw new IOException(Ui.Get(series==50?"Runtime.Need50":"Runtime.NeedCommunity"));
        return new(target??NR,file,pin,new FileInfo(Local.In(Local.Lib,file)).Length);
    }
    public Asset Get(string source,string? target=null)
    {
        if(!Hashes.TryGetValue(source,out var hash))throw new IOException(Ui.Get("Packages.MissingComponentEntryFor")+source);
        source=runtimeFiles.GetValueOrDefault(source,source);
        // The SDK and Streamline bundles contain byte-identical NGX files. Store one copy.
        if(source.StartsWith(C+"Streamline/nvngx_dlss",StringComparison.Ordinal)&&source.EndsWith(".dll"))
        {
            var sdk=SDK+Path.GetFileName(source);
            if(Hashes.GetValueOrDefault(sdk)==hash&&File.Exists(Local.In(Local.Lib,sdk)))source=sdk;
        }
        var file=new FileInfo(Local.In(Local.Lib,source));
        if(!file.Exists)throw new IOException(Ui.Get("Packages.MissingFromRequiredFiles")+source);
        return new(target??file.Name,source,hash,file.Length);
    }
    public string Template(string source)
    {
        var asset=Get(source);
        string file=Local.In(Local.Lib,source);
        if(Local.Hash(file)!=asset.Hash)throw new IOException(Ui.Get("Packages.TemplateChanged")+source);
        return File.ReadAllText(file);
    }
    public void DiscoverChicken()
    {
        var opt=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=3,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true};
        foreach(string manifest in Directory.EnumerateFiles(Local.Lib,"dfc-payload.json",opt))
        {
            if(Local.Hash(manifest)!=DfcManifest){ChickenError=Ui.Get("Packages.UnknownChickenManifestUseThe");continue;}
            var folder=Path.GetRelativePath(Local.Lib,Path.GetDirectoryName(manifest)!).Replace('\\','/')+"/";
            using var doc=JsonDocument.Parse(File.ReadAllBytes(manifest));
            var payload=doc.RootElement.GetProperty("files").EnumerateObject().ToArray();
            if(!payload.All(f=>File.Exists(Local.In(Local.Lib,folder+f.Name))))continue;
            foreach(var f in payload)Hashes[folder+f.Name]=f.Value.GetString()!;
            DfcRoot=folder;ChickenPath=Path.GetDirectoryName(manifest);
            return;
        }
        var paths=Directory.EnumerateFiles(Local.Lib,"*",opt).Where(x=>Regex.IsMatch(Path.GetFileName(x),
            @"^(?:Deep[ ._-]*Fried[ ._-]*Chicken.*\.zip|deep-fried-chicken\.addon64)$",RegexOptions.IgnoreCase)
            && !x.Contains(@"\payload\",StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc);
        foreach(string path in paths)
        {
            try {ImportChicken(path);return;}
            catch(Exception e){ChickenError=e.Message;}
        }
    }
    public void ImportChicken(string path)
    {
        if(Dfc7)throw new IOException(Ui.Get("Packages.TheVerifiedDeepFriedChicken"));
        var assets=new List<Asset>();
        bool isZip=path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
        using var zip=isZip?ZipFile.OpenRead(path):null;
        foreach(string name in new[]{"deep-fried-chicken.addon64","deep-fried-chicken-nvngx.dll","deep-fried-chicken.cfg"})
        {
            const int limit=100*1024*1024;
            byte[] bytes;
            if(zip!=null)
            {
                var files=zip.Entries.Where(a=>Path.GetFileName(a.FullName).Equals(name,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(files.Length!=1 || files[0].Length is <=0 or >limit)throw new InvalidDataException(Ui.Get("Packages.ExpectedExactlyOne")+name+Ui.Get("Packages.InTheAuthorZIP"));
                using var src=files[0].Open();
                bytes=new byte[files[0].Length];
                src.ReadExactly(bytes);
            }
            else
            {
                string f=Local.In(Path.GetDirectoryName(path)!,name);
                if(!File.Exists(f) || new FileInfo(f).Length is <=0 or >limit)throw new InvalidDataException(Ui.Get("Packages.MissingOrInvalid")+name);
                bytes=File.ReadAllBytes(f);
            }
            if(!name.EndsWith(".cfg"))
            {
                using var pe=new System.Reflection.PortableExecutable.PEReader(new MemoryStream(bytes));
                if(!pe.PEHeaders.IsDll || pe.PEHeaders.CoffHeader.Machine!=System.Reflection.PortableExecutable.Machine.Amd64)
                    throw new InvalidDataException(name+Ui.Get("Packages.MustBeA64Bit"));
            }
            assets.Add(Asset.Content(name,"Imported • "+name,bytes));
        }
        ChickenFiles=assets.ToArray();ChickenPath=path;ChickenError="";
    }
}

sealed class Ini(string template="")
{
    readonly List<string> lines=template.ReplaceLineEndings("\n").Split('\n').ToList();
    public void Set(string section,string key,object value)
    {
        int start=lines.FindIndex(s=>s.Trim().Equals("["+section+"]",StringComparison.OrdinalIgnoreCase));
        if(start<0){lines.Add("");start=lines.Count;lines.Add("["+section+"]");}
        int i=start+1;
        var str=key+"="+(value is bool flag ? flag?"true":"false":Convert.ToString(value,CultureInfo.InvariantCulture));
        for(;i<lines.Count&&!lines[i].TrimStart().StartsWith('[');i++)
        {
            int n=lines[i].IndexOf('=');
            if(n>0 && lines[i][..n].Trim().Equals(key,StringComparison.OrdinalIgnoreCase)){lines[i]=str;return;}
        }
        lines.Insert(i,str);
    }
    public override string ToString()=>string.Join("\r\n",lines).Trim()+"\r\n";
}

record Settings(Game Game, Engine Engine, Api Api, bool NativeDlss, bool NativeFg, bool AddFg,
    bool Mfg, int Multiplier, int Strength, int Scale,int Passes,bool Before,bool Hdr=false,string? HdrFile=null,bool Bridge=false,
    bool Hsf=false, bool FrameWarp=false, string? WarpFile=null,int Series=40,int TurkeyStage=2,RadeonTuning? RadeonSetup=null,string? PaidVersion=null)
{
    public bool Paid => Engine is Engine.Paid15 or Engine.Paid16;
    public bool InjectFg => (!NativeFg || UseHsf) && (AddFg||Mfg);
    public bool UseGeneration => InjectFg || Mfg;
    public bool UseHsf => Engine==Engine.HsfOnly || Hsf;
    public int Factor => Mfg?Multiplier:2;
    public string Label => Engine switch{Engine.Amd=>"DLSSNR-AMD",Engine.OptiScaler=>"OptiScaler",Engine.ShortFuse=>"RenoDX · ShortFuse",Engine.Lecram=>"RenoDX · Lecram",Engine.Turkey=>"Stuffed Turkey",Engine.Paid15 or Engine.Paid16=>$"Lecram {PaidVersion??(Engine==Engine.Paid15?"15":"16")} (Paid)",Engine.HsfOnly=>"HSF only",_=>"Deep Fried Chicken"};
}

partial class Plan(Settings settings, Library? library)
{
    public readonly Settings S=settings;
    Library lib=>library??throw new InvalidOperationException();
    public List<Asset> Files=[];
    public List<string> Notes=[], Errors=[], Modules=[];
    public string Instructions="";
    public bool VkLayer;
    public bool IsHosted;
    public bool CanInstall => Errors.Count==0 && Files.Count>0;
    public bool CanExport => CanInstall && !S.Paid && S.Engine is not (Engine.Chicken or Engine.Turkey or Engine.Amd) && !S.UseHsf;
    public string Detail => string.Join("\n\n",Errors.Concat(Notes).Append(Instructions).Where(x=>x!=""))+
        "\n\n"+string.Join("\n",Files.Select(a=>$"{a.Target}    ←    {a.Source}"));
    public void Add(Asset file)
    {
        if(Files.Any(a=>a.Target.Equals(file.Target,StringComparison.OrdinalIgnoreCase)))throw new IOException(Ui.Get("Packages.DuplicateFileTarget")+file.Target);
        Files.Add(file);
    }
    void FileFrom(string from,string? to=null) => Add(from==Library.NR?lib.Neural(S.Series,to):lib.Get(from,to));
    void C(string from,string? to=null) => FileFrom(Library.C+from,to);
    void Tree(string src,string dest,Func<string,bool>? allow=null)
    {
        string prefix=Library.C+src+"/";
        foreach(string k in lib.Hashes.Keys.Where(k=>k.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))
        {
            string relative=k[prefix.Length..];
            if(allow==null||allow(relative))FileFrom(k,dest+relative);
        }
    }
    public static Plan Build(Settings s,Library l,bool existing=false)
    {
        if(s.Paid)s=s with {PaidVersion=l.Paid.VersionOf(s.Engine),NativeFg=s.NativeFg||s.Game.OffersFg(s.Api),FrameWarp=false,WarpFile=null};
        var p=new Plan(s,l);
        try{p.Prepare(existing);}
        catch(Exception e){p.Errors.Add(e.Message);}
        return p;
    }
    void Prepare(bool existing)
    {
        var g=S.Game;
        bool x64=g.X64, opt=S.Engine==Engine.OptiScaler, sf=S.Engine==Engine.ShortFuse, dfc=S.Engine==Engine.Chicken;
        var api=S.Api;
        if(g.Block!=""){Errors.Add(Ui.Get("Packages.InstallationUnavailable")+g.Block+Ui.Get("Packages.KeepThisGameUnmodified"));return;}
        if(S.Engine==Engine.Amd)throw new InvalidOperationException(Ui.Get("Radeon.Unsupported"));
        if(S.Series is 20 or 30&&S.Engine!=Engine.HsfOnly)Notes.Add(Ui.Get("Packages.CheckThatTheSelectedNR"));
        if(g.XboxPackage!=null)
            Notes.Add(Ui.Get("Packages.XboxWinGDK"));
        if(existing){Errors.Add(Ui.Get("Packages.ThisGameHasAnInstallation"));return;}
        if(api==Api.Unknown){Errors.Add(Ui.Get("Packages.SelectTheRenderingAPIUsed"));return;}
        if(S.Series is not (20 or 30 or 40 or 50)){Errors.Add(Ui.Get("Packages.OnlyNVIDIARTX2030"));return;}
        if(g.ReportApis.Length>0&&!g.ReportApis.Contains(api)){Errors.Add(Ui.Get("Packages.SelectAGraphicsAPIListed"));return;}
        if(api==Api.OpenGL && (S.Mfg || S.AddFg&&!S.UseHsf)){Errors.Add(Ui.Get("Packages.OpenGLPermitsOnlyHSF2"));return;}
        if(S.Multiplier<(S.UseHsf && S.Series!=40?2:3) || S.Multiplier>(S.UseHsf||S.Paid?6:4) || S.Scale is <33 or >100 || S.Passes is <1 or >3 || S.Strength is <0 or >100)
            throw new InvalidDataException(Ui.Get("Packages.InvalidProfileValues"));
        bool older=api is Api.DX9 or Api.DX10 or Api.OpenGL;
        bool native=S.NativeDlss && !older && x64;
        bool gen=S.UseGeneration;
        if(S.NativeFg && S.AddFg && !S.UseHsf)Errors.Add(Ui.Get("Packages.TurnOnNativeFrameGeneration"));
        if(S.NativeFg && (older||!x64))Errors.Add(Ui.Get("Packages.NativeDLSSGRequiresA"));
        if(api!=g.Api && g.Api!=Api.Unknown)Notes.Add(Ui.Get("Packages.APIManuallySelectedUseThe"));
        if(S.Mfg&&!S.NativeFg)Notes.Add(Ui.Get("Packages.MFGIncludesTheMissingFG"));
        if(S.Hdr && (!x64 || api!=Api.DX12 || !S.Paid && S.Engine is not (Engine.ShortFuse or Engine.Lecram) || S.HdrFile==null))Errors.Add(Ui.Get("Packages.OptionalHDRRequiresAMatching"));
        if(S.FrameWarp && (!x64||api!=Api.DX12||!S.UseHsf||!native||g.ReLimiter))
            Errors.Add(Ui.Get("Packages.FrameWarpRequiresHSFX64"));
        if(S.UseHsf)
        {
            if(!S.InjectFg)Errors.Add(Ui.Get("Packages.ChooseHSFGeneration"));
            if(S.NativeFg)Notes.Insert(0,Ui.Get("Packages.DisableTheGameSOwn"));
            var issue=HsfIssue(S.Engine,api,x64,S.NativeFg,S.Bridge);
            if(issue!="")Errors.Add(issue);
        }
        if(Errors.Count!=0)return;
        if(S.Paid){PaidNr();CheckConflicts();return;}
        if(S.Engine==Engine.HsfOnly)
        {
            var rs=ReShade(api);
            InstallHsf(rs,false);
            Add(Asset.Text("ReShade.ini",rs.ToString()));
            CheckConflicts();return;
        }
        if(S.Engine==Engine.Turkey)
        {
            Turkey();CheckConflicts();return;
        }
        if(dfc && lib.Dfc7)
        {
            Chicken7(native);
            CheckConflicts();
            return;
        }
        bool legacyOpt=opt&&(!x64||api==Api.DX10||api==Api.OpenGL);
        bool modernOpt=opt&&!legacyOpt;
        bool sfHost=sf&&(!native || api!=Api.DX12);
        if(sfHost)Notes.Add(Ui.Get("Packages.ExperimentalShortFuseHelperFeederSends"));
        if(gen && !S.UseHsf && (api is Api.DX10 or Api.OpenGL || (!x64 && api is not (Api.DX9 or Api.DX11))))
            Errors.Add(Ui.Get("Packages.ThisEngineHasNoVerified"));
        if(dfc && lib.ChickenFiles.Length==0)Errors.Add(lib.ChickenError==""?Ui.Get("Packages.ImportTheOriginalDeepFried"):lib.ChickenError);
        bool dxvk=!x64 && gen && !S.UseHsf && (api==Api.DX9 || api==Api.DX11);
        bool vk=api==Api.Vulkan || dxvk;
        bool bridge=S.Bridge && S.Engine==Engine.Lecram && native && (api==Api.DX11 || api==Api.Vulkan);
        bool feeder=legacyOpt||sfHost||(!opt&&!sf&&(!native || dfc && api!=Api.DX12));
        IsHosted=feeder && (!x64 || api==Api.DX10 || sfHost || (gen&&!opt));
        string host=IsHosted?"host64/":"";
        if(api==Api.DX9 && !dxvk)
        {
            Modules.Add(Ui.Get("Packages.DgVoodoo2878DX11"));
            C($"dgVoodoo/MS/{(x64?"x64":"x86")}/D3D9.dll","d3d9.dll");
            var dg=new Ini(lib.Template("Components/dgVoodoo/dgVoodoo.conf"));
            dg.Set("General","OutputAPI","d3d11_fl11_0");
            dg.Set("DirectX","DisableAndPassThru",false);dg.Set("DirectX","VideoCard","internal3D");
            dg.Set("DirectX","VRAM","1GB");dg.Set("DirectX","dgVoodooWatermark",false);
            Add(Asset.Text("dgVoodoo.conf",dg.ToString()));
        }
        if(dxvk)
        {
            Modules.Add(Ui.Get("Packages.DXVK321X86"));
            if(api==Api.DX9)C("dxvk-3.2.1/x32/d3d9.dll");
            else{C("dxvk-3.2.1/x32/d3d11.dll");C("dxvk-3.2.1/x32/dxgi.dll");}
            Add(Asset.Text("dxvk.conf","dxvk.allowFse = False\n"));
        }
        if(api==Api.DX10)Notes.Add(Ui.Get("Packages.DX10UsesASeparateD3D11"));
        FileFrom(Library.NR,host+Library.NR);
        Modules.Add(Ui.Get(S.Series==50?"Runtime.Nvidia":"Runtime.Community"));
        if(!native||bridge ||feeder)
        {
            FileFrom(Library.SDK+"nvngx_dlss.dll",host+"nvngx_dlss.dll");
            Modules.Add(Ui.Get("Packages.NVIDIASuperResolution"));
        }
        if(opt)Opti(host,legacyOpt,vk,native);
        if(!modernOpt || S.Hdr)
        {
            var ini=new Ini();
            if(IsHosted)
            {
                Modules.Add(Ui.Get("Packages.64BitHelper"));
                C("Feeder/host64/dlss5-feed-host64.exe",host+"dlss5-feed-host64.exe");
                C("ReShade/ReShade64.dll",host+"dxgi.dll");
            }
            bool layer=vk&&!modernOpt;
            VkLayer=layer;
            string rs=x64?"ReShade64":"ReShade32";
            Modules.Add(Ui.Get("Packages.ReShade68")+(layer?Ui.Get("Packages.VulkanLayer"):x64?"64-bit":"32-bit"));
            string proxy=modernOpt?"ReShade64.dll":api==Api.OpenGL?"opengl32.dll":"dxgi.dll";
            if(layer)
            {
                C("ReShade/"+rs+".dll","NR-Vulkan/"+rs+".dll");
                C("ReShade/"+rs+".json","NR-Vulkan/"+rs+".json");
                Notes.Add(Ui.Get("Packages.StartWithLaunchVulkanIn"));
            }
            else C("ReShade/"+rs+".dll",proxy);
            ini.Set("ADDON","AddonPath",@".\");
            if(S.Hdr)AddHdr();
            var consumer=IsHosted?new Ini():ini;
            if(sf)
            {
                Modules.Add(Ui.Get("Packages.ShortFusePresetsAB"));
                FileFrom("ShortFuse/renodx-dlss.addon64",host+"renodx-dlss.addon64");
                if(sfHost)consumer.Set("ADDON","AddonPath",@".\");
                consumer.Set("RENODX-DLSS","DirectNeuralRenderingHookStage",2);
                consumer.Set("RENODX-DLSS","OptionsMode",0);
            }
            if(S.Engine==Engine.Lecram)
            {
                Modules.Add(Ui.Get("Packages.LecramV108"));
                FileFrom("Lecram/renodx-dlss5.addon64",host+"renodx-dlss5.addon64");
                consumer.Set("RenoDX.DLSS5","EnableHooks",2);
                consumer.Set("RenoDX.DLSS5","NeuralUplift",1);
                if(bridge&&api==Api.DX11)consumer.Set("RenoDX.DLSS5","DX11Source","foreign");
            }
            if(dfc)
            {
                Modules.Add(Ui.Get("Packages.DeepFriedChicken"));
                foreach(var a in lib.ChickenFiles)Add(a with { Target=host+a.Target });
                consumer.Set("ADDON","LoadFromDllMain","deep-fried-chicken.addon64");
                Notes.Add(Ui.Get("Packages.ImportedThirdPartyFilesConfirm"));
                if(native && feeder)Notes.Add(Ui.Get("Packages.TurnTheGameSOwn"));
            }
            if(bridge){FileFrom("Packages/dlss5-bridge.addon64");Modules.Add(Ui.Get("Packages.DLSS5Bridge14"));}
            if(feeder)Feed(ini);
            if(IsHosted)
            {
                consumer.Set("GENERAL","EffectSearchPaths",@".\");
                consumer.Set("GENERAL","TextureSearchPaths",@".\");
                Add(Asset.Text(host+"ReShade.ini",consumer.ToString()));
            }
            if(gen&&!modernOpt && !S.UseHsf && Errors.Count==0)Generation(ini,dxvk);
            if(S.UseHsf)InstallHsf(ini,feeder);
            Add(Asset.Text("ReShade.ini",ini.ToString()));
        }
        if(gen&&!S.UseHsf)Modules.Add(S.Mfg?Ui.Get("Packages.MFG0Requested",S.Factor):Ui.Get("Packages.AddedFG2"));
        if(!modernOpt)Instructions=Ui.Get("Packages.OpenHomeForReShade")+(feeder?Ui.Get("Packages.ConfirmDepthMotionAndActive"):"")+(IsHosted?Ui.Get("Packages.AltCOpensFeederControls"):"")+(gen&&!S.UseHsf?Ui.Get("Packages.CtrlHomeOpensMFGUnlock"):"")+Instructions;
        else Instructions=Ui.Get("Packages.PressInsertForOptiScalerConfirm");
        if(native && !feeder)Instructions+=Ui.Get("Packages.EnableDLSSInTheGame");
        if(S.NativeFg&&!S.UseHsf)Instructions+=Ui.Get("Packages.ControlFrameGenerationInGame");
        if(gen)Instructions+=Ui.Get("Packages.CheckTheDeliveredMultiplierIn");
        CheckConflicts();
    }

    // Version 7 has a self-contained input path. In particular, never combine it
    // with the earlier DFC + Feeder implementation, dgVoodoo or the DX11 bridge.
    void Chicken7(bool native)
    {
        bool x64=S.Game.X64;
        string prefix=lib.DfcRoot+(x64?"64-bit/":"32-bit/");
        Modules.Add(Ui.Get("Packages.DeepFriedChicken70"));
        Modules.Add(Ui.Get(S.Series==50?"Runtime.Nvidia":"Runtime.Community"));
        FileFrom(Library.NR,"DeepFriedChicken/"+Library.NR);
        if(!native){FileFrom(Library.SDK+"nvngx_dlss.dll");Modules.Add(Ui.Get("Packages.NVIDIASuperResolution"));}
        var ini=ReShade(S.Api);
        foreach(string file in lib.Hashes.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)))
        {
            string relative=file[prefix.Length..];
            if(relative.StartsWith("optional-d3d9on12/"))continue;
            if(relative!="deep-fried-chicken.cfg"){FileFrom(file,relative);continue;}
            string cfg=lib.Template(file);
            if(S.InjectFg)
            {
                cfg=Regex.Replace(cfg,@"(?m)^experimental_fg2x_enabled=\d+","experimental_fg2x_enabled=1");
                cfg=Regex.Replace(cfg,@"(?m)^experimental_fg_multiplier=\d+","experimental_fg_multiplier="+S.Factor);
            }
            Add(Asset.Text(relative,cfg));
        }
        if(!x64)
        {
            Modules.Add(Ui.Get("Packages.DFC32BitBridgeDfc"));
            ini.Set("GENERAL","PresetPath",@".\NR-Chicken.ini");
            const string feed="DFC_Universal_Feed@DFC_Universal_Feed.fx";
            Add(Asset.Text("NR-Chicken.ini",$"Techniques={feed}\nTechniqueSorting={feed}\n"));
        }
        else Modules.Add(native?Ui.Get("Packages.NativeDLSSInput"):Ui.Get("Packages.DFCMotionAndDepth"));
        if(S.InjectFg)
        {
            if(!File.Exists(Path.Combine(S.Game.Folder,"nvngx_dlssg.dll")))FileFrom(Library.SDK+"nvngx_dlssg.dll");
            Modules.Add(Ui.Get("Packages.DFCFrameGeneration")+S.Factor+Ui.Get("Packages.Requested"));
            Notes.Add(S.Mfg?Ui.Get("Packages.UseBorderlessModeAndChoose"):Ui.Get("Packages.UseBorderlessOrWindowedMode"));
        }
        else if(S.Mfg && S.NativeFg)
        {
            Generation(ini,false);
            Modules.Add(Ui.Get("Packages.NativeFGMFG")+S.Factor+Ui.Get("Packages.Requested"));
            Notes.Add(Ui.Get("Packages.UseTheGameSNative"));
        }
        Add(Asset.Text("ReShade.ini",ini.ToString()));
        Instructions=Ui.Get("Packages.HomeOpensTheDeepFried")+(!x64?Ui.Get("Packages.ConfirmDFCUniversalFeedIs"):"")+
            (S.NativeFg?Ui.Get("Packages.UseTheGameSOwn"):"")+(S.InjectFg?Ui.Get("Packages.VerifyTheEngineAndMultiplier"):"")+
            Ui.Get("Packages.CheckPlacementAndMotionBefore");
    }

    void Opti(string host,bool legacy,bool vk,bool native)
    {
        string pkg=legacy?"OptiHost":"F5";
        string proxy=legacy||vk?"winmm.dll":"dxgi.dll";
        Modules.Add(legacy?Ui.Get("Packages.OptiScalerNR0893"):Ui.Get("Packages.OptiScalerF50143"));
        if(legacy)Notes.Add(Ui.Get("Packages.ThisRouteUsesTheFeeder"));
        C(pkg+"/OptiScaler.dll",host+proxy);
        if(!legacy)C(pkg+"/nvngx.dll_dlssnr.dll",host+"nvngx.dll_dlssnr.dll");
        bool add=S.InjectFg && !legacy, multi=S.Mfg&&!legacy;
        bool xe=add && S.Api!=Api.DX12;
        Tree(pkg+"/OptiScaler",host+"OptiScaler/",file=>!file.StartsWith("streamline/")||(add||multi)&&!xe);
        var ini=new Ini(lib.Template("Components/"+pkg+"/OptiScaler.ini"));
        void Nr(string k,object val)=>ini.Set("DlssNr",k,val);
        ini.Set("Upscalers","Dx12Upscaler","dlss");
        if(S.Api is Api.DX11 or Api.DX9)ini.Set("Upscalers","Dx11Upscaler","dlss_12");
        if(vk)ini.Set("Upscalers","VulkanUpscaler","dlss");
        ini.Set("Log","LogToFile",true);ini.Set("Log","LogLevel",2);
        ini.Set("ProcessFilter","TargetProcessName",IsHosted?"dlss5-feed-host64.exe":S.Game.FileName);
        Nr("Enabled",true);Nr("RunBeforeSR",S.Before);Nr("Passes",S.Passes);
        Nr("WorkingScale",S.Scale/100m);Nr("Intensity",S.Strength/100m);
        if(!legacy)
        {
            bool optical=!native;
            Nr("NativeMotion",optical);Nr("NativeDepthFinder",optical);
            bool simple=optical && !add && (S.Api is Api.DX12 or Api.DX11 or Api.DX9);
            Nr("NativeInput",simple);Nr("FinishedPicture",simple);
            Nr("NativeUpscaler",optical&&!simple);
            Nr("NativeFrameGenerationOnly",vk&&native&&add);
            if(optical)
            {
                Modules.Add(Ui.Get("Packages.OpticalF5LowMotionAndDepth"));
                if(simple)Notes.Add(Ui.Get("Packages.F5LowUsesTheFinishedPicture"));
            }
            ini.Set("Plugins","LoadReshade",S.Hdr);
            ini.Set("FrameGen","Enabled",add?"true":"auto");
            ini.Set("FrameGen","FGInput",add?"upscaler":"nofg");
            ini.Set("FrameGen","FGOutput",add&&xe?"xefg":add?"dlssg":"nofg");
            ini.Set("FrameGen","External",S.NativeFg&&!multi);
            if(add)ini.Set("FrameGen","FGNvngxReplacement","None");
            ini.Set("MFGUnlock","RTX40",S.Series==40&&multi&&!xe);
            ini.Set("MFGUnlock","RTX2030",false);
            ini.Set("MFGUnlock","XeFG",multi&&xe);
            if(add||multi)
            {
                if(add)ini.Set(xe?"XeFG":"DLSSG","InterpolationCount",S.Factor-1);
                if(multi&&!add)ini.Set("DLSSG","OverrideInterpolationCount",S.Factor-1);
                Modules.Add(xe?Ui.Get("Packages.XeFGF5Bridge"):add?Ui.Get("Packages.NVIDIAStreamline21416"):Ui.Get("Packages.NativeDLSSG"));
                if(multi)Modules.Add(Ui.Get("Packages.F5BuiltInMFGUnlock"));
                if(xe)Notes.Add(Ui.Get("Packages.ThisAPIUsesOptiScalerS"));
            }
        }
        Add(Asset.Text(host+"OptiScaler.ini",ini.ToString()));
    }

    void Feed(Ini rs)
    {
        Modules.Add(Ui.Get("Packages.DLSS5Feeder200"));
        C("Feeder/"+(!S.Game.X64?"dlss5-feed.addon32":IsHosted?"dlss5-feed-helper.addon64":"dlss5-feed.addon64"));
        Tree("Feeder/reshade-shaders","reshade-shaders/");
        rs.Set("GENERAL","EffectSearchPaths",@".\reshade-shaders\Shaders");
        rs.Set("GENERAL","TextureSearchPaths",@".\reshade-shaders\Textures");
        rs.Set("GENERAL","PresetPath",@".\NR-Feeder.ini");
        if(S.Api==Api.DX9)rs.Set("DEPTH","DepthCopyBeforeClears",1);
        bool launch=S.UseHsf&&lib.Launchpad;
        bool sm4=S.Api==Api.DX10 || S.UseHsf&&!launch;
        if(sm4)
        {
            Tree("Lumenite/LumeniteFX-mainline","reshade-shaders/",p=>p.StartsWith("Shaders/")||p.StartsWith("Textures/"));
            Modules.Add(S.UseHsf?Ui.Get("Packages.LumeniteFXSharedFlow"):Ui.Get("Packages.LumeniteFXKernelSM4"));
        }
        string chain=(launch?"MartysMods_Launchpad@MartysMods_LAUNCHPAD.fx,":sm4?"Lumenite_Kernel@lumenite_Kernel.fx,":"")+"DLSS5_Feed@DLSS5_Feed.fx";
        Add(Asset.Text("NR-Feeder.ini",$"Techniques={chain}\nTechniqueSorting={chain}\n\n[DLSS5_Feed.fx]\nPreprocessorDefinitions=DLSS5_MV_PROVIDER={(launch?1:sm4?3:5)}\n"));
    }

    void Generation(Ini rs,bool x86,bool unlockOnly=false)
    {
        var cfg=new Ini();
        cfg.Set("DLSSG","AddFrameGeneration",S.InjectFg&&!unlockOnly?1:0);
        cfg.Set("DLSS5","Enabled",0);
        var core=x86?new Ini():rs;
        core.Set("RenoDX.MFGUnlock","ForceMultiplier",S.Factor);
        core.Set("RenoDX.MFGUnlock","DynamicMFG",0);
        string baseDir=x86?"MFGUnlock-Helper64/":"";
        if(x86)
        {
            Modules.Add(Ui.Get("Packages.MFGUnlock211"));
            C("MFG32/vulkan-1.dll");
            Tree("MFG32/MFGUnlock-Helper64",baseDir);
            Add(Asset.Text(baseDir+"MFGUnlock-Core.ini",core.ToString()));
            Notes.Add(Ui.Get("Packages.ExperimentalDualHelperRouteRecheck"));
        }
        else
        {
            Modules.Add(Ui.Get("Packages.MFGUnlock2112"));
            FileFrom("Packages/renodx-mfgunlock.addon64");
            rs.Set("ADDON","LoadFromDllMain",S.Engine==Engine.Chicken && !IsHosted?"deep-fried-chicken.addon64,renodx-mfgunlock.addon64":"renodx-mfgunlock.addon64");
        }
        Add(Asset.Text(baseDir+"MFGAdaUnlock.ini",cfg.ToString()));
        if(S.InjectFg&&!unlockOnly)
        {
            Modules.Add(Ui.Get("Packages.NVIDIAStreamline21416"));
            foreach(var dll in new[]{"sl.interposer.dll","sl.reflex.dll","sl.pcl.dll","sl.dlss_g.dll","sl.common.dll","nvngx_dlssg.dll","nvngx_dlss.license.txt","reflex.license.txt"})
                C("Streamline/"+dll,baseDir+"MFGUnlock-Streamline/"+dll);
            foreach(var notice in new[]{"Streamline-3rd-party-licenses.md","Streamline-LICENSE.txt"})
                C("F5/OptiScaler/streamline/"+notice,baseDir+"MFGUnlock-Streamline/"+notice);
            if(!S.NativeDlss)Notes.Add(Ui.Get("Packages.FGUsesEstimatedMotionWhere"));
        }
    }
    void AddHdr()
    {
        if(S.HdrFile==null)return;
        string name=Path.GetFileName(S.HdrFile);
        if(!Regex.IsMatch(name,@"^renodx[-_][A-Za-z0-9._-]+\.addon64$",RegexOptions.IgnoreCase)||name.Contains("dlss",StringComparison.OrdinalIgnoreCase)||name.Contains("mfg",StringComparison.OrdinalIgnoreCase))
            throw new IOException(Ui.Get("Packages.ChooseAGameSpecificRenodx"));
        var info=new FileInfo(S.HdrFile);
        if(!info.Exists||info.Length>120*1024*1024)throw new IOException(Ui.Get("Packages.InvalidHDRAddOn"));
        using(var pe=new System.Reflection.PortableExecutable.PEReader(info.OpenRead()))
            if(!pe.PEHeaders.IsDll||pe.PEHeaders.CoffHeader.Machine!=System.Reflection.PortableExecutable.Machine.Amd64)
                throw new IOException(Ui.Get("Packages.TheHDRAddOnMust"));
        Add(Asset.Content(name,"Imported HDR",File.ReadAllBytes(S.HdrFile)));
        Modules.Add(Ui.Get("Packages.RenoDXHDR")+name);
        Notes.Add(Ui.Get("Packages.VerifyTheHDRModMatches"));
    }
    public static bool IsConflict(string name)=>Regex.IsMatch(name,
        @"^(dlssnr_amd|renodx-dlss.*|deep-fried-chicken|stuffed-turkey|hsf|dlss5-.*|alexs-toolkit|renodx-mfgunlock)\.addon(64|32)$|^(OptiScaler\.ini|OptiScaler\.dll|ReShade\.ini|dxgi\.dll|d3d9\.dll|d3d11\.dll|d3d12\.dll|version\.dll|winmm\.dll|dinput8\.dll|opengl32\.dll|vulkan-1\.dll|nvngx_dlssnr\.dll|ReShade(32|64)\.dll)$",RegexOptions.IgnoreCase);
    void CheckConflicts()
    {
        var dir=S.Game.Folder;
        foreach(string path in Directory.EnumerateFiles(dir))
        {
            string name=Path.GetFileName(path);
            if(IsConflict(name) && !KeepExistingProxy(S,name))
                Errors.Add(Ui.Get("Packages.ExistingLoaderOrSettingsFound")+name+Ui.Get("Packages.RestoreThePreviousModOr"));
        }
        foreach(var f in Files)
        {
            var path=Local.In(dir,f.Target);
            if(File.Exists(path)||Directory.Exists(path))
            {
                if(f.Target=="nvngx_dlss.dll" && File.Exists(path)){Notes.Add(Ui.Get("Packages.PreservingTheGameSOwn"));continue;}
                if(Errors.Count<7)Errors.Add(Ui.Get("Packages.ExistingFileWouldConflict")+f.Target);
            }
        }
        Files.RemoveAll(f=>f.Target=="nvngx_dlss.dll" && File.Exists(Path.Combine(dir,f.Target)));
    }
}
