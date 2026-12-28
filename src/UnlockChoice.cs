using System.IO.Compression;

namespace Dlss5Pilot;

readonly record struct UnlockChoice(bool Dash,bool Reported,bool Related,Api Api)
{
    public static bool Supports(Api api)=>api is Api.DX11 or Api.DX12 or Api.Vulkan;
    public static UnlockChoice For(Game game,Api api)
    {
        var reports=game.Reports.Where(r=>r.Api==api).ToArray();
        bool primary=reports.Any(r=>r.Unlock),alternate=reports.Any(r=>r.Unlocker);
        return new(!primary&&alternate,primary||alternate,game.RelatedReport,api);
    }
    public string Status
    {
        get
        {
            string package=Ui.Get(Dash?"Unlock.Alternate":"Unlock.Preferred");
            if(!Reported)return Ui.Get("Unlock.Untested",package);
            string mod=Ui.Get(Dash?"Unlock.AlternateName":"Unlock.PreferredName");
            return Ui.Get(Related?"Unlock.Related":"Unlock.Reported",mod,Api,package);
        }
    }
}

partial class Plan
{
    void PaidUnlock(Ini ini)
    {
        var choice=UnlockChoice.For(S.Game,S.Api);
        if(!choice.Reported)Notes.Add(choice.Status);
        bool externalGeneration=!S.NativeFg&&S.Api!=Api.DX12;
        if(!choice.Dash)
        {
            Generation(ini,false,unlockOnly:!externalGeneration);
            return;
        }

        const string archive="MFG Unlocker/MFGUnlocker-v1.8.2.zip";
        const string digest="B8CD74E4AED75478E0A93E81E66C26FCB3E4EE22EA4533E3D95DF4B2F16C1A35";
        string path=Local.In(Local.Lib,archive);
        if(!File.Exists(path))throw new IOException(Ui.Get("Unlock.Missing",archive));
        using var stream=File.OpenRead(path);
        if(Convert.ToHexString(SHA256.HashData(stream))!=digest)throw new IOException(Ui.Get("Unlock.Invalid",archive));
        stream.Position=0;
        using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
        void Include(string entry,string target)
        {
            var item=zip.GetEntry(entry)??throw new IOException(Ui.Get("Unlock.Invalid",archive));
            using var source=item.Open();
            var bytes=new byte[checked((int)item.Length)];
            source.ReadExactly(bytes);
            Add(Asset.Content(target,archive+"/"+entry,bytes));
        }

        string[] candidates=["version.dll","winmm.dll"];
        var available=candidates.Where(n=>!File.Exists(Path.Combine(S.Game.Folder,n))&&
            !Directory.Exists(Path.Combine(S.Game.Folder,n))).ToArray();
        HashSet<string> imports=new(StringComparer.OrdinalIgnoreCase);
        if(S.Game.XboxPackage==null)imports=Scanner.ReadPe(S.Game.Exe).imports;
        var target=available.FirstOrDefault(imports.Contains)??available.FirstOrDefault()
            ??throw new IOException(Ui.Get("Unlock.Conflict"));
        if(!imports.Contains(target))Notes.Add(Ui.Get("Unlock.Unverified",target));
        Include("MFGUnlocker.dll",target);
        if(externalGeneration)
            foreach(string file in new[]{"sl.interposer.dll","LICENSE-Streamline.txt","Streamline-3rd-party-licenses.md"})
                Include("Only for games without DLSS/RTXMFG-Streamline/"+file,"RTXMFG-Streamline/"+file);
        Modules.Add(Ui.Get("Unlock.Alternate")+" · "+target);
    }
}
