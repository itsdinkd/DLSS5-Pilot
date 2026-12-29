using System.IO.Compression;

namespace Dlss5Pilot;

static partial class Testing
{
    const string Host="dlss5-nr-host/nr-host64.exe";
    const string Free="Lecram/";
    static string Marker(Engine engine,string name)=>$"Pilot inert test data / {engine} / {name}";
    static string Digest(Engine engine,string name)=>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Marker(engine,name))));

    internal static PaidLibrary PaidFixtures()
    {
        if(!IsFixture(Local.Lib))throw new InvalidOperationException();
        return new(new[]{Engine.Paid15,Engine.Paid16}.ToDictionary(e=>e,
            e=>PaidLibrary.Names(e).ToDictionary(name=>name,name=>Digest(e,name))));
    }

    internal static void UseFreeFixtures(Dictionary<string,string> hashes)
    {
        if(!IsFixture(Local.Lib))throw new InvalidOperationException();
        foreach(var name in hashes.Keys.Where(k=>k.StartsWith(Free,StringComparison.Ordinal)).ToArray())
            hashes[name]=Digest(Engine.Lecram,name);
    }

    static void PrepareLibrary(bool quick)
    {
        Assert(IsFixture(Local.Lib)&&!Directory.Exists(Local.Lib),"isolated component library");
        string upgrade=Path.Combine(Scratch!,"upgrade");
        string prior=Directory.CreateDirectory(Path.Combine(upgrade,"required files","Deep Fried Chicken v7.0.1")).FullName;
        Directory.CreateDirectory(Path.Combine(upgrade,"required","DFC"));
        string before=Directory.CreateDirectory(Path.Combine(upgrade,"required files","Runtimes","Pilot")).FullName;
        string after=Directory.CreateDirectory(Path.Combine(upgrade,"required","Runtimes","Pilot")).FullName;
        File.WriteAllText(Path.Combine(before,"local"),"user");
        File.WriteAllText(Path.Combine(before,"same"),"old");
        File.WriteAllText(Path.Combine(after,"same"),"new");
        File.WriteAllText(Path.Combine(prior,"dummy"),"fixture");
        Local.PrepareLibrary(upgrade);
        Assert(File.Exists(Path.Combine(upgrade,"required","DFC","dummy")),"upgrade legacy package");
        Assert(File.ReadAllText(Path.Combine(after,"local"))=="user"&&File.ReadAllText(Path.Combine(after,"same"))=="new"&&
            File.ReadAllText(Path.Combine(before,"same"))=="old","shared runtime migration preserves both conflicting files");
        Directory.CreateDirectory(prior);
        File.WriteAllText(Path.Combine(prior,"dummy"),"keep");
        Local.PrepareLibrary(upgrade);
        Assert(File.ReadAllText(Path.Combine(prior,"dummy"))=="keep"&&File.ReadAllText(Path.Combine(upgrade,"required","DFC","dummy"))=="fixture","upgrade preserves conflicts");
        string Destination(string name)
        {
            var path=Local.In(Local.Lib,name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return path;
        }

        // Exercise both discovery paths. The ordinary release digests must reject these text files.
        string folder=PaidLibrary.Folder(Engine.Paid15)+"/";
        foreach(var name in PaidLibrary.Names(Engine.Paid15))
            File.WriteAllText(Destination(folder+name),Marker(Engine.Paid15,name));
        using(var zip=ZipFile.Open(Destination("fixture-v16.zip"),ZipArchiveMode.Create))
        {
            foreach(var name in PaidLibrary.Names(Engine.Paid16))
            {
                using var stream=zip.CreateEntry("v16/"+name).Open();
                stream.Write(Encoding.UTF8.GetBytes(Marker(Engine.Paid16,name)));
            }
        }
        string next=PaidLibrary.Folder(Engine.Paid16)+"/";
        foreach(var name in PaidLibrary.Names(Engine.Paid16))
            File.WriteAllText(Destination(next+name),Marker(Engine.Paid16,name));
        string addon=Destination(next+"dlss5-nr.addon64");
        string manifestPath=Destination(next+"dlss5-nr.build.json");
        File.WriteAllText(manifestPath,JsonSerializer.Serialize(new {build_name="v16 Beta",addon_sha256=Local.Hash(addon)}));
        File.WriteAllText(Destination(next+"RELEASE-NOTES.md"),"# DLSS5 NR v16 Beta (16.0.0-beta.99)");
        Assert(!new PaidLibrary().Has(Engine.Paid16),"update rejects mismatched host add-on");
        File.Copy(addon,Destination(next+"dlss5-nr-host/dlss5-nr.addon64"),true);
        var update=new PaidLibrary();
        Assert(update.Has(Engine.Paid16)&&update.UserBuild(Engine.Paid16)&&update.VersionOf(Engine.Paid16)=="16.0.0-beta.99","new extracted release discovered");
        File.Delete(manifestPath);
        var normal=new PaidLibrary();
        Assert(!normal.Has(Engine.Paid15)&&!normal.Has(Engine.Paid16),"release pins reject test data");
        var host=Destination(folder+Host);
        File.WriteAllText(host,Marker(Engine.Paid16,Host));
        var mixed=PaidFixtures();
        Assert(!mixed.Has(Engine.Paid15)&&mixed.Has(Engine.Paid16),"reject mixed hosts");
        File.WriteAllText(host,Marker(Engine.Paid15,Host));

        // Only named non-Lecram inputs are read. Never enumerate the user's library or its ZIPs.
        var source=Local.In(Local.Root,"required");
        bool Stage(string name)
        {
            if(name.Contains("Lecram",StringComparison.OrdinalIgnoreCase)||
                name.Contains("nr-host",StringComparison.OrdinalIgnoreCase)||
                name.Contains("latewarp",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(name);
            var path=Local.In(source,name);
            if(!File.Exists(path))return false;
            File.Copy(path,Destination(name));
            return true;
        }
        var catalog=Library.ReadCatalog(out var shaders);
        foreach(var name in catalog.Keys.Concat(shaders.Keys))
        {
            if(name.StartsWith(Free,StringComparison.Ordinal))
                File.WriteAllText(Destination(name),Marker(Engine.Lecram,name));
            else Stage(name);
        }
        Stage(RuntimePack.Official);
        Stage("MFG/MFGUnlocker-v1.8.2.zip");
        const string chicken="DFC/payload/";
        const string manifest=chicken+"dfc-payload.json";
        if(Stage(manifest))
        {
            Assert(Local.Hash(Destination(manifest))==Library.DfcManifest,"Chicken manifest");
            using var doc=JsonDocument.Parse(File.ReadAllBytes(Destination(manifest)));
            foreach(var file in doc.RootElement.GetProperty("files").EnumerateObject())Stage(chicken+file.Name);
        }
        if(!quick)
            foreach(bool x64 in new[]{false,true})Stage("AMD/"+Radeon.Release+"/"+Radeon.Archive(x64));
    }
}
