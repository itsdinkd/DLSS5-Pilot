namespace Dlss5Pilot;

record Entry(string File,string Sha,string Source);
record Receipt(string Exe, string Title, string Engine, string Api, DateTime Created, bool Vulkan,
    string Instructions, string[] Modules, List<Entry> Entries, List<string> CreatedDirs, bool Complete, string Transaction,Settings? Choice=null);
static class Install
{
    public static string RecordFile(string exe)=>Path.Combine(Local.State,Local.Id(exe)+".json");
    public static Receipt? Read(string exe)
    {
        var name=RecordFile(exe);
        if(!File.Exists(name))return null;
        var r=JsonSerializer.Deserialize<Receipt>(File.ReadAllText(name))??throw new IOException(Ui.Get("Install.EmptyInstallationRecord"));
        if(!r.Exe.Equals(exe,StringComparison.OrdinalIgnoreCase)||!Guid.TryParseExact(r.Transaction,"N",out _))
            throw new IOException(Ui.Get("Install.InstallationRecordDoesNotMatch"));
        return r;
    }
    public static IEnumerable<Receipt> Installed()
    {
        if(!Directory.Exists(Local.State))yield break;
        foreach(var file in Directory.EnumerateFiles(Local.State,"*.json"))
        {
            Receipt? r;
            try {r=JsonSerializer.Deserialize<Receipt>(File.ReadAllText(file));}
            catch{continue;}
            if(r!=null && file.Equals(RecordFile(r.Exe),StringComparison.OrdinalIgnoreCase))yield return r;
        }
    }
    static IDisposable Lock(string exe)
    {
        Directory.CreateDirectory(Local.State);
        var locker=new FileStream(Path.Combine(Local.State,"working.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
        try
        {
            bool busy=false;
            foreach(var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                using(proc)
                {
                    try {busy|=string.Equals(proc.MainModule?.FileName,exe,StringComparison.OrdinalIgnoreCase);}
                    catch{busy=true;}
                }
            }
            if(busy)throw new IOException(Ui.Get("Install.CloseTheGameBeforeInstalling"));
            return locker;
        }
        catch{locker.Dispose();throw;}
    }
    static void Persist(Receipt r)=>Local.Save(RecordFile(r.Exe),JsonSerializer.Serialize(r,Local.Json));
    public static string Export(Plan plan,IProgress<string>? progress=null)
    {
        if(!plan.CanExport || plan.S.Game.Block.Length>0)throw new IOException(Ui.Get("Install.ThisProfileIsAvailableOnly"));
        var dir=Path.Combine(Local.State,"exports",Path.GetFileNameWithoutExtension(plan.S.Game.Exe),
            $"{plan.S.Engine}-{plan.S.Api}-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}");
        string files=Path.Combine(dir,"files");
        if(Directory.Exists(dir))throw new IOException(Ui.Get("Install.ExportDestinationIsAlreadyIn"));
        Directory.CreateDirectory(files);
        var saved=new List<string>();
        try
        {
            int i=0;
            foreach(var a in plan.Files)
            {
                i++;
                progress?.Report(Ui.Get("Install.Exporting0Of12",i,plan.Files.Count,Path.GetFileName(a.Target)));
                string target=Local.In(files,a.Target);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if(File.Exists(target))throw new IOException(Ui.Get("Install.FileAppearedWhileExporting")+target);
                saved.Add(target);a.Write(target);
            }
            string note=$"Private local package for {plan.S.Game.FileName}\n{plan.S.Label}   ·   {plan.S.Api}\n\n";
            note+="The files folder is a staged game-directory layout. Pilot's install and restore features track only installations made with Review installation. Keep the NR runtime and loader together. Use Pilot's Launch Vulkan option for local ReShade layers. Do not redistribute third-party binaries.\n\n";
            note+=plan.Detail+"\n\nSHA-256\n"+string.Join("\n",plan.Files.Select(a=>a.Hash+"  "+a.Target));
            Local.Save(Path.Combine(dir,"Package.txt"),note);
            return dir;
        }
        catch
        {
            foreach(var file in saved)if(File.Exists(file))File.Delete(file);
            throw;
        }
    }
    public static Receipt Apply(Plan plan,IProgress<string>? progress=null)
    {
        var g=plan.S.Game;
        if(!plan.CanInstall||g.Block.Length>0)throw new IOException(Ui.Get("Install.ResolveThePackageWarningsFirst"));
        using var locker=Lock(g.Exe);
        if(Read(g.Exe)!=null)throw new IOException(Ui.Get("Install.RestoreTheCurrentInstallationBefore"));
        if(!File.Exists(g.Exe))throw new IOException(Ui.Get("Install.TheGameHasMoved"));
        var verify=new Compatibility();verify.Load();
        var current=Scanner.Analyze(g.Exe,verify);
        if(current.Block.Length>0||current.X64!=g.X64||current.Exe!=g.Exe||current.XboxPackage!=g.XboxPackage)
            throw new IOException(Ui.Get("Install.GameIdentificationChangedOrAnti"));
        if(Directory.EnumerateFiles(g.Folder).Any(p=>Plan.IsConflict(Path.GetFileName(p))&&!Plan.KeepExistingProxy(plan.S,Path.GetFileName(p))) ||
            plan.S.UseHsf && Directory.Exists(Path.Combine(g.Folder,"HSF_streamline","mods")) ||
            plan.S.FrameWarp && (current.ReLimiter||g.WarpPath!=current.WarpPath))
            throw new IOException(Ui.Get("Install.AModOrRuntimeAppeared"));
        var proxy=plan.Files.FirstOrDefault(a=>a.Source.EndsWith("stuffed-turkey-native-ngx-proxy.dll"));
        if(proxy!=null&&current.XboxPackage==null&&!Scanner.ReadPe(g.Exe).imports.Contains(proxy.Target))throw new IOException(Ui.Get("Install.GameImportsChangedScanAgain"));
        if(new DriveInfo(Path.GetPathRoot(g.Exe)!).AvailableFreeSpace < plan.Files.Sum(a=>a.Size)+8*1024*1024)
            throw new IOException(Ui.Get("Install.InsufficientSpaceOnTheGame"));
        var r=new Receipt(g.Exe,g.Name,plan.S.Label,plan.S.Api.ToString(),DateTime.UtcNow,plan.VkLayer,
            plan.Instructions,plan.Modules.ToArray(),[],[],false,Guid.NewGuid().ToString("N"),
            plan.S with { Game=g with { Reports=[] }, HdrFile=null,WarpFile=null });
        var files=plan.Files.OrderBy(a=>IsLoader(a.Target)?1:0).ToList();
        foreach(var asset in files)
        {
            string dst=Local.In(g.Folder,asset.Target);
            if(File.Exists(dst)||Directory.Exists(dst))throw new IOException(Ui.Get("Install.AlreadyExists")+dst);
            for(string? dir=Path.GetDirectoryName(dst);dir!=null&&!Directory.Exists(dir);dir=Path.GetDirectoryName(dir))
            {
                string sub=Path.GetRelativePath(g.Folder,dir);
                if(!r.CreatedDirs.Contains(sub))r.CreatedDirs.Add(sub);
            }
            r.Entries.Add(new(asset.Target,asset.Hash,asset.Source));
        }
        Persist(r);
        var done=new List<Entry>();
        try
        {
            int i=0;
            foreach(var asset in files)
            {
                i++;
                progress?.Report(Ui.Get("Install.Verifying0Of12",i,files.Count,Path.GetFileName(asset.Target)));
                string dst=Local.In(g.Folder,asset.Target);
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                string temp=dst+"."+r.Transaction+".part";
                if(File.Exists(temp))throw new IOException(Ui.Get("Install.UnfinishedTemporaryFileFound"));
                try {asset.Write(temp); File.Move(temp,dst,false);done.Add(r.Entries[i-1]);}
                finally {if(File.Exists(temp))File.Delete(temp);}
            }
            r=r with {Complete=true}; Persist(r);return r;
        }
        catch(Exception e)
        {
            try {Undo(r with {Entries=done},false,null);}
            catch(Exception undo){throw new IOException(e.Message+Ui.Get("Install.RecoveryPending")+undo.Message,e);}
            throw new IOException(Ui.Get("Install.InstallRolledBack")+e.Message,e);
        }
    }
    static bool IsLoader(string file)=>file is "dxgi.dll" or "winmm.dll" or "opengl32.dll" or "d3d9.dll" or "vulkan-1.dll";
    public static string Restore(string exe,IProgress<string>? progress=null)
    {
        using var locker=Lock(exe);
        var r=Read(exe)??throw new IOException(Ui.Get("Install.NoInstallationFound"));
        return Undo(r,true,progress);
    }
    static string Undo(Receipt r,bool keepChanges,IProgress<string>? progress)
    {
        string root=Path.GetDirectoryName(r.Exe)!;
        string archive=Path.Combine(Local.State,"saved",Local.Id(r.Exe),DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
        int changed=0,removed=0;
        // Preserve edits to managed files before removing them. Unknown, game-created files are never deleted.
        foreach(var e in r.Entries.AsEnumerable().Reverse())
        {
            var file=Local.In(root,e.File);
            if(file.Equals(r.Exe,StringComparison.OrdinalIgnoreCase))throw new IOException(Ui.Get("Install.RefusingToModifyTheGame"));
            string temp=file+"."+r.Transaction+".part";
            if(!r.Complete&&File.Exists(temp))File.Delete(temp);
            if(!File.Exists(file))continue;
            progress?.Report(Ui.Get("Install.Checking")+e.File);
            var actual=Local.Hash(file);
            if(actual!=e.Sha)
            {
                if(!r.Complete || !keepChanges)continue;
                var copy=Local.In(archive,e.File);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file,copy);
                if(Local.Hash(copy)!=actual)throw new IOException(Ui.Get("Install.CannotPreserveEditedFile")+file);
                changed++;
            }
            File.Delete(file);removed++;
        }
        foreach(string d in r.CreatedDirs.OrderByDescending(x=>x.Length))
        {
            string path=Local.In(root,d);
            if(Directory.Exists(path)&&!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path,false);
        }
        File.Delete(RecordFile(r.Exe));
        return Ui.Get("Install.Removed0ManagedFiles",removed)+(changed==0?"":Ui.Get("Install.Preserved0ChangedFilesIn",changed,archive))+
            (r.Choice?.FrameWarp==true&&r.Choice.UseHsf?Ui.Get("Install.HSFMayAlsoHaveCopied"):"");
    }
    public static void LaunchVulkan(Receipt r)
    {
        if(!r.Vulkan||!r.Complete||!File.Exists(r.Exe))throw new IOException(Ui.Get("Install.ACompleteVulkanInstallationIs"));
        var db=new Compatibility();db.Load();
        var g=Scanner.Analyze(r.Exe,db);
        if(g.Block!="")throw new IOException(Ui.Get("Install.ProtectedTitleDetected"));
        foreach(var a in r.Entries.Where(e=>e.File.StartsWith("NR-Vulkan/")))
            if(Local.Hash(Local.In(g.Folder,a.File))!=a.Sha)throw new IOException(Ui.Get("Install.TheReShadeVulkanLayerChanged"));
        var start=new ProcessStartInfo(r.Exe){WorkingDirectory=g.Folder,UseShellExecute=false};
        string layer=Local.In(g.Folder,"NR-Vulkan");
        start.Environment["VK_ADD_LAYER_PATH"]=layer;
        start.Environment["VK_INSTANCE_LAYERS"]="VK_LAYER_reshade";
        Process.Start(start)?.Dispose();
    }
    public static string Diagnostics(Receipt r)
    {
        string dir=Path.GetDirectoryName(r.Exe)!;
        var lines=new List<string>();
        bool evaluated=false,pass=false,created=false,failed=false;
        List<string> missing=[];
        foreach(var a in r.Entries)
        {
            string f=Local.In(dir,a.File);
            if(!File.Exists(f))missing.Add("Missing  "+a.File);
            else if(!f.EndsWith(".ini",StringComparison.OrdinalIgnoreCase)&&!f.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase)&&Local.Hash(f)!=a.Sha)
                missing.Add("Changed  "+a.File);
        }
        bool amd=r.Choice?.Engine==Engine.Amd;
        foreach(var prefix in amd?new[]{""}:new[]{"","host64/","MFGUnlock-Helper64/","HSF_streamline/"})
        foreach(var n in amd?new[]{"ReShade.log","dlssnr-amd.log"}:new[]{"OptiScaler.log","ReShade.log","dlss5-feed.log","dlss5-feed-host.log","deep-fried-chicken.log","deep-fried-chicken-hooks.log","dfc-helper64-core.log","dfc-universal-feed.log","dlss5-bridge.log","MFGAdaUnlock.log","MFGUnlock-Core.log","MFGUnlock32.log","HSF.log","stuffed-turkey.log","stuffed-turkey-host64.log"})
        {
            string path=Local.In(dir,prefix+n);
            if(!File.Exists(path)||File.GetLastWriteTimeUtc(path)<r.Created.AddSeconds(-2))continue;
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            stream.Seek(Math.Max(0,stream.Length-1024*1024),SeekOrigin.Begin);
            using var sr=new StreamReader(stream);
            string log=sr.ReadToEnd();
            evaluated|=Regex.IsMatch(log,@"feature 18 evaluation succeeded|NR vendor evaluate end: result=0x00000001 threw=false",RegexOptions.IgnoreCase);
            if(n=="deep-fried-chicken.log")evaluated|=Regex.IsMatch(log,@"evaluate #\d+ .*-> 0x00000001 Success");
            pass|=Regex.IsMatch(log,@"DLSS-NR model passes: configured \d+, effective [1-9]|card=active|DLSS-NR AutoMask readback:.*result 0x1",RegexOptions.IgnoreCase);
            created|=Regex.IsMatch(log,@"DLSS-NR model feature created|feature 18 created|neural model created \(feature 18\)|neural model \(feature 18\) loaded",RegexOptions.IgnoreCase);
            failed|=Regex.IsMatch(log,@"DLSS-NR (?:create failed|did not run|unavailable|evaluate failed)|NR vendor evaluate end: result=0xBAD|feature 18 evaluation failed",RegexOptions.IgnoreCase);
            var excerpt=log.Split('\n').Where(x=>Regex.IsMatch(x,@"DLSS[-_ ]?NR|neural|MFG|dlss5|multiplier|error|failed|no pass|virtual upscaler|feature 18|HSF|DLSS-?G|Reflex|latewarp|frame gen|evaluate #\d+",RegexOptions.IgnoreCase))
                .TakeLast(9).Select(x=>x.Trim()[..Math.Min(x.Trim().Length,320)]).ToList();
            lines.Add(prefix+n+"\n"+(excerpt.Count==0?Ui.Get("Install.NoRelevantActivityInThe"):string.Join("\n",excerpt)));
        }
        string status=evaluated?Ui.Get("Install.SuccessfulNeuralRenderingEvaluationRecorded"):pass?Ui.Get("Install.ActiveNeuralRenderingPassRecorded"):created?Ui.Get("Install.NeuralModelCreatedNoConfirmed"):Ui.Get("Install.AwaitingEvidenceOfANeural");
        if(r.Choice?.Engine==Engine.HsfOnly)status=Ui.Get("Install.HSFOnlyConfirmFRAMEGEN");
        if(failed)status+=Ui.Get("Install.ARuntimeErrorWasAlso");
        return status+"\n\n"+(missing.Count==0?Ui.Get("Install.AllManagedBinariesMatchThe"):string.Join("\n",missing))+
            "\n\n"+(lines.Count==0?Ui.Get("Install.NoFreshRuntimeEvidenceLaunch"):string.Join("\n\n",lines))+
            Ui.Get("Install.ConfirmActivePassesInThe");
    }
}
