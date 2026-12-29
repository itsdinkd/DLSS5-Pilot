using System.IO.Compression;
namespace Dlss5Pilot;

// Only file names and release digests belong in the app. Owners supply the packages.
sealed class PaidLibrary
{
    static readonly Dictionary<Engine,Dictionary<string,string>> releases=new(){
        [Engine.Paid15]=new(){
            ["INSTALL.txt"]="D4877924BC540C9D4BB3D0239078CC0FDB388997560CE4A0A0C8C3E0305827AE",
            ["THIRD-PARTY-NOTICES.txt"]="D680079A02D5F1F23F955309C0810C59BE6F316344EB21EEEC8F4D2402365508",
            ["dlss5-nr-host/nr-host64.exe"]="27F88EEDCD23884C6BC97D285FC3A78A9590F2E8CDCFBEB677D13FAB5A266549",
            ["dlss5-nr.addon64"]="87F5D47FC071186E67742202358476928FF3191A027EC2D3CEE3EBE3FAF2EB5C",
            ["dlss5-nr.addon32"]="4A8A85235D26D98DEED4826A074F9AA4049958D25EFBF79F7DAAF7EEBA3C19E4",
            ["dlss5-nr.build.json"]="FCB39293B26509FF5DEFFFC4C651346D4133EDC184CE099DEE04C1F8DA5641D9",
            ["dlss5-nr-host/ReShade64.dll"]="9FB63580C8B11EE37242E49F4F03BFA9CD00765D1A13EA46412801E634D8D898",
            ["dlss5-nr-host/dlss5-nr.addon64"]="87F5D47FC071186E67742202358476928FF3191A027EC2D3CEE3EBE3FAF2EB5C",
            ["RELEASE-NOTES.md"]="8ABDD9A125E930ACE0C670E165686AC5979BC74E338855520DC381660A5B8057",
        },
        [Engine.Paid16]=new(){
            ["INSTALL.txt"]="BF4FA610F18BF468DDC3C3667BCB6D997C96445E42D7E151C77DF1832B40F74C",
            ["THIRD-PARTY-NOTICES.txt"]="E24D0F231D5DD34B634ACB5752C6136AC150CC5A73396900F5C7596A54CBD08A",
            ["dlss5-nr-host/nr-host64.exe"]="2373299AA76CF2B5D3A154E1A582F3C8CAE2F8EBAC46C08525F5FCD5DF98955A",
            ["dlss5-nr.addon64"]="68FF6195C3DA4182667CBC899190C5289BB67E078E6CCBE3277DACB9AFBD136F",
            ["dlss5-nr.addon32"]="0EA316A573D0F6C2B9C0D66538802CAB0FEDD9719E3C751F45F464F6231B31D7",
            ["dlss5-nr.build.json"]="3AEB2BFFEDE1C03811221D555E42E36CA1C3E57C143604614A8D01BF8EBFF3BD",
            ["dlss5-nr-host/ReShade64.dll"]="9FB63580C8B11EE37242E49F4F03BFA9CD00765D1A13EA46412801E634D8D898",
            ["dlss5-nr-host/dlss5-nr.addon64"]="68FF6195C3DA4182667CBC899190C5289BB67E078E6CCBE3277DACB9AFBD136F",
            ["RELEASE-NOTES.md"]="8BABA6FC6DC955AAC51765850CC2A4046716B2B3FCB7E8CB1BA46CC100058557",
        },
    };
    static readonly Dictionary<string,string> beta13=new(){
        ["dlss5-nr-host/dlss5-nr.addon64"]="EF11DD8E04BC903AF38D7E2F729B7D4FCB0821C48F9C55E1E9E132548BCDA350",
        ["dlss5-nr-host/nr-host64.exe"]="A2C6F710E0E432CCC0F66818A685ADAFF9E980CAF38FF89C8D9EABB6F7D3B58D",
        ["dlss5-nr-host/ReShade64.dll"]="9FB63580C8B11EE37242E49F4F03BFA9CD00765D1A13EA46412801E634D8D898",
        ["dlss5-nr.addon32"]="D673FB6D0A6BD6DA72660BA5874E1ACFFDE18940A7EB260E8D95ADF78B334FF4",
        ["dlss5-nr.addon64"]="EF11DD8E04BC903AF38D7E2F729B7D4FCB0821C48F9C55E1E9E132548BCDA350",
        ["dlss5-nr.build.json"]="A3F817BE1C8B66E6F75AB1CC0E62C47267EA89C3F9770027CDD895964BEB9B8C",
        ["INSTALL.txt"]="BF4FA610F18BF468DDC3C3667BCB6D997C96445E42D7E151C77DF1832B40F74C",
        ["RELEASE-NOTES.md"]="2EE5CF26D818689A0A82AC0357E7F4EFAACE0D50EA886EF78DE6F0A7B07FF2FE",
        ["THIRD-PARTY-NOTICES.txt"]="E24D0F231D5DD34B634ACB5752C6136AC150CC5A73396900F5C7596A54CBD08A",
    };
    readonly Dictionary<Engine,string> versions=[];
    public string VersionOf(Engine e)=>versions.GetValueOrDefault(e,e==Engine.Paid15?"15.6.84":"16.0.0-beta.13");
    public bool UserBuild(Engine e)=>versions.ContainsKey(e)&&versions[e]!="16.0.0-beta.7";
    IEnumerable<(Engine Engine,Dictionary<string,string> Files)> Builds()
    {
        if(ReferenceEquals(pins,releases))yield return (Engine.Paid16,beta13);
        foreach(var pair in pins)yield return (pair.Key,pair.Value);
    }
    // Only explicitly placed, extracted releases may opt into a new version.
    // The manifest identifies the add-on, not the authenticity of the other binaries.
    void ReadUpdate(string folder,Engine engine)
    {
        int major=engine==Engine.Paid15?15:16;
        var assets=new List<Asset>();
        var hashes=new Dictionary<string,string>();
        foreach(var name in Names(engine))
        {
            string path=Local.In(folder,name);
            var info=new FileInfo(path);
            if(!info.Exists||info.Length is <=0 or >80000000)return;
            if(name=="dlss5-nr.build.json"&&info.Length>4096)return;
            string hash=Local.Hash(path);
            hashes[name]=hash;
            assets.Add(new(name,Path.GetRelativePath(Local.Lib,path),hash,info.Length));
        }
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Local.In(folder,"dlss5-nr.build.json")));
        var m=doc.RootElement;
        if(!m.TryGetProperty("build_name",out var title)||!Regex.IsMatch(title.GetString()??"",$@"^v{major}\b",RegexOptions.IgnoreCase)||
           !m.TryGetProperty("addon_sha256",out var sha)||!hashes["dlss5-nr.addon64"].Equals(sha.GetString(),StringComparison.OrdinalIgnoreCase)||
           hashes["dlss5-nr.addon64"]!=hashes["dlss5-nr-host/dlss5-nr.addon64"])return;
        using var notes=File.OpenText(Local.In(folder,"RELEASE-NOTES.md"));
        var match=Regex.Match(notes.ReadLine()??"",$@"\b{major}\.\d{{1,4}}\.\d{{1,4}}(?:-(?:alpha|beta|rc)\.?\d{{1,4}})?\b");
        if(!match.Success||match.Value is "15.6.84" or "16.0.0-beta.7" or "16.0.0-beta.13")return;
        foreach(var (family,known) in Builds())
        {
            if(known["dlss5-nr.build.json"]==hashes["dlss5-nr.build.json"])return;
            if(family!=engine&&new[]{"dlss5-nr-host/nr-host64.exe","dlss5-nr.addon64","dlss5-nr.addon32"}.Any(k=>hashes[k]==known[k]))return;
        }
        versions[engine]=match.Value;
        found[engine]=assets.ToArray();
    }
    readonly Dictionary<Engine,Asset[]> found=[];
    internal static string Folder(Engine e)=>e switch
    {
        Engine.Paid15=>"Lecram15",
        Engine.Paid16=>"Lecram16",
        _=>throw new ArgumentOutOfRangeException(nameof(e))
    };
    public bool Has(Engine e)=>found.ContainsKey(e);
    public Asset[] Files(Engine e)=>found.TryGetValue(e,out var files)?files:throw new IOException(Ui.Get("Paid.AddYourMatchingDLSS5NR",Folder(e)));
    internal static IEnumerable<string> Names(Engine engine)=>releases[engine].Keys;
    readonly Dictionary<Engine,Dictionary<string,string>> pins;
    public PaidLibrary():this(releases){}
    internal PaidLibrary(Dictionary<Engine,Dictionary<string,string>> pins)
    {
        this.pins=pins;
        var opt=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=3,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
        foreach(var build in Directory.EnumerateFiles(Local.Lib,"dlss5-nr.build.json",opt))
        {
            try
            {
                var directory=Path.GetDirectoryName(build)!;
                bool matched=false;
                foreach(var (e,list) in Builds())
                {
                    if(Local.Hash(build)!=list["dlss5-nr.build.json"])continue;
                    matched=true;
                    var folder=directory;
                    if(found.ContainsKey(e)&&!folder.Equals(Local.In(Local.Lib,Folder(e)),StringComparison.OrdinalIgnoreCase))continue;
                    var assets=new List<Asset>();
                    foreach(var (file,hash) in list)
                    {
                        var path=Local.In(folder,file);
                        if(Local.Hash(path)!=hash)throw new IOException(Ui.Get("Paid.DifferentAddOnBuild"));
                        assets.Add(new(file,Path.GetRelativePath(Local.Lib,path),hash,new FileInfo(path).Length));
                    }
                    found[e]=assets.ToArray();
                    versions.Remove(e);
                    if(ReferenceEquals(list,releases[Engine.Paid16]))versions[e]="16.0.0-beta.7";
                }
                if(!matched&&ReferenceEquals(pins,releases))
                    foreach(var e in releases.Keys)
                        if(directory.Equals(Local.In(Local.Lib,Folder(e)),StringComparison.OrdinalIgnoreCase))
                            ReadUpdate(directory,e);
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException){}
        }
        if(found.Count==2)return;
        foreach(var zip in Directory.EnumerateFiles(Local.Lib,"*.zip",opt))
        {
            if(Path.GetRelativePath(Local.Lib,zip).StartsWith("Packages\\",StringComparison.OrdinalIgnoreCase))continue;
            try {ReadZip(zip);} catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException){}
            if(found.Count==2)break;
        }
    }
    public void ReadZip(string path)
    {
        using var z=ZipFile.OpenRead(path);
        foreach(var entry in z.Entries.Where(x=>x.Name=="dlss5-nr.build.json"&&x.Length<4096))
        {
            var prefix=entry.FullName[..^entry.Name.Length];
            using var input=entry.Open();
            var digest=Convert.ToHexString(SHA256.HashData(input));
            foreach(var (e,list) in Builds())
            {
                if(found.ContainsKey(e)||digest!=list[entry.Name])continue;
                var assets=new List<Asset>();
                foreach(var (file,hash) in list)
                {
                    var item=z.GetEntry(prefix+file);
                    if(item==null||item.Length is <=0 or >40000000)throw new InvalidDataException();
                    using var stream=item.Open();
                    var bytes=new byte[item.Length];stream.ReadExactly(bytes);
                    var asset=Asset.Content(file,"Private ZIP • "+file,bytes);
                    if(asset.Hash!=hash)throw new InvalidDataException();
                    assets.Add(asset);
                }
                found[e]=assets.ToArray();
                if(ReferenceEquals(list,releases[Engine.Paid16]))versions[e]="16.0.0-beta.7";
            }
        }
    }
}
partial class Plan
{
    void PaidNr()
    {
        if(S.Hsf||S.Bridge)throw new IOException(Ui.Get("Paid.PaidNRUsesItsOwn"));
        bool unlock=S.Mfg&&S.Series==40;
        if(S.NativeFg&&S.Mfg&&!unlock)throw new IOException(Ui.Get("Generation.Native"));
        bool nrGeneration=S.InjectFg&&(!unlock||S.Api==Api.DX12&&!S.NativeFg);
        if(S.UseGeneration && (!S.Game.X64 || S.Series<40 || (unlock?!UnlockChoice.Supports(S.Api):S.Api!=Api.DX12)))
            throw new IOException(Ui.Get("Paid.UseNativeFGInGame"));
        var ini=ReShade(S.Api);
        if(lib.Paid.UserBuild(S.Engine))Notes.Insert(0,Ui.Get("Paid.UserBuild",lib.Paid.VersionOf(S.Engine)));
        foreach(var a in lib.Paid.Files(S.Engine))Add(a);
        Modules.Add(S.Label);
        FileFrom(Library.NR);
        const string runtime="DLSS5-NR-runtime/";
        FileFrom(Library.SDK+"nvngx_dlss.dll",runtime+"dlss/310.9.16/nvngx_dlss.dll");
        const string section="RenoDX.DLSS5";
        ini.Set(section,"NRNvidiaPath",Local.In(S.Game.Folder,runtime.TrimEnd('/')));
        if(!S.NativeFg)ini.Set(section,"NRFrameGen",nrGeneration?1:0);
        if(unlock)PaidUnlock(ini);
        if(nrGeneration)
        {
            foreach(var f in new[]{"sl.interposer.dll","sl.common.dll","sl.dlss_g.dll","sl.reflex.dll","sl.pcl.dll","nvngx_dlssg.dll"})
                C("Streamline/"+f,runtime+"streamline/2.14.16/"+f);
            ini.Set(section,"NRFrameGenMultiplier",S.Factor-2);
            Modules.Add(Ui.Get("Paid.NRFrameGeneration")+S.Factor+Ui.Get("Paid.Requested"));
        }
        if(S.Hdr)AddHdr();
        Add(Asset.Text("ReShade.ini",ini.ToString()));
        Modules.Add(Ui.Get("Paid.NRHostLocalNVIDIARuntime"));
        Instructions=Ui.Get("Paid.HomeOpensDLSS5NRShift")+
            (nrGeneration?Ui.Get("Generation.Verify"):S.NativeFg?Ui.Get("Paid.KeepFrameGenerationUnderGame"):"")+
            (unlock?Ui.Get(UnlockChoice.For(S.Game,S.Api).Dash?"Unlock.DashKeys":"Unlock.RenoKeys"):"")+
            (S.Engine==Engine.Paid16?Ui.Get("Paid.CheckFrameWarpInThe"):"");
        Notes.Add(Ui.Get("Paid.PersonalPaidPackageOtherCompatible"));
    }
}
