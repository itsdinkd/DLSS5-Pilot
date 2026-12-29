using System.Windows;
using System.IO.Compression;

namespace Dlss5Pilot;

static partial class Testing
{
    static void VerifyNewFeatures(Library library,Game game,Game old,Game blocked,Settings settings,bool quick)
    {
        foreach(int series in new[]{20,30,40,50})
        {
            var p=Plan.Build(settings with {Series=series,Mfg=false},library);
            Assert(p.CanInstall&&p.Files.Single(f=>f.Target==Library.NR).Hash==
                (series==50?Library.OfficialNR:Library.CompatNR),"runtime "+series);
        }
        var gpu=new GpuDevice("AMD Radeon RX 9070 XT",true,4);
        var amd=new MainWindow(gpu);
        Assert(amd.PaidSetup.Visibility==Visibility.Collapsed&&amd.ImportLink.Visibility==Visibility.Collapsed,"no DFC channel on Radeon");
        Assert(amd.RadeonModes.Visibility==Visibility.Visible&&amd.RadeonOptions.Visibility==Visibility.Visible&&
            amd.GeForceEngines.Visibility==Visibility.Collapsed&&amd.GenCard.Visibility==Visibility.Collapsed&&
            amd.NativeBox.Visibility==Visibility.Collapsed&&amd.PreSr.Visibility==Visibility.Collapsed&&
            amd.ApiBox.Items.Count==6&&amd.GpuValue.Text==gpu.Name,"Radeon-only controls");
        Assert(amd.CompatibilityHeading.Visibility==Visibility.Collapsed&&amd.Verdict.Visibility==Visibility.Collapsed&&
            amd.Note.Visibility==Visibility.Collapsed&&amd.ReportButton.Visibility==Visibility.Collapsed&&
            amd.SearchApi.Visibility==Visibility.Collapsed&&amd.CacheInfo.Visibility==Visibility.Collapsed&&
            amd.ApiBox.Visibility==Visibility.Visible,"Radeon API selector only");
        amd.ShowGame(blocked);
        Assert(amd.Warning.Text.Contains(blocked.Block),"Radeon protected-game reason remains visible");
        Assert(!amd.Submit.IsEnabled&&!amd.BenchButton.IsEnabled&&!amd.CalibrateButton.IsEnabled,"AMD protected game");
        amd.ShowGame(old with {Api=Api.DX12});
        Assert(!amd.Submit.IsEnabled&&amd.ApiBox.SelectedIndex==0,"AMD x86 DX12");
        var limited=game with {Reports=[game.Reports[0] with {Api=Api.DX12}]};
        amd.ShowGame(limited);
        amd.ApiBox.SelectedIndex=(int)Api.Vulkan;
        Assert(amd.ApiBox.SelectedIndex==(int)Api.Vulkan&&amd.Submit.IsEnabled&&amd.BenchButton.IsEnabled&&
            amd.ReportButton.Visibility==Visibility.Collapsed,"Radeon ignores GeForce report restrictions");
        amd.ShowGame(game);
        Assert(amd.Submit.IsEnabled&&amd.BenchButton.IsEnabled&&amd.CalibrateButton.IsEnabled&&
            amd.SharePanel.Visibility==Visibility.Collapsed&&amd.RenoMode.IsChecked==true&&amd.SmallModel.IsChecked==true,"AMD initial profile");
        amd.StartGuide();
        for(int i=0;i<20;i++)
        {
            Assert(amd.Guide.Visibility==Visibility.Visible&&amd.GuideCopy.Text.Length>0&&
                !Regex.IsMatch(amd.GuideCopy.Text,"NVIDIA|OptiScaler|HSF|GeForce|Lecram"),"AMD tour "+i);
            amd.NextGuide(amd,new RoutedEventArgs());
        }
        Assert(amd.Guide.Visibility==Visibility.Collapsed,"AMD tour completion");
        amd.BaseRate.Value=100;amd.MeasuredCost.Value=2.5;
        Assert(amd.AverageValue.Text==Ui.Get("Performance.Fps",80),"AMD FPS override");
        amd.Preset.SelectedIndex=1;
        Assert(amd.Scale.Value==75&&amd.Strength.Value==80&&amd.MeasuredCost.Value==0,"AMD balanced");
        amd.Preset.SelectedIndex=2;
        amd.Passes.SelectedIndex=1;
        Assert(amd.Preset.SelectedIndex==3&&amd.CostDetail.Text.StartsWith("2"),"AMD custom two passes");
        amd.Preset.SelectedIndex=2;
        Assert(amd.AcceptReading(CaptureStep.Baseline,100)==CaptureCue.Next&&amd.AcceptReading(CaptureStep.Engine,73)==CaptureCue.Saved&&
            amd.AverageValue.Text==Ui.Get("Performance.Fps",73)&&amd.SharePanel.Visibility==Visibility.Visible,"AMD local benchmark");
        var legacy=Calibration.Identity(game,Engine.Amd,Api.DX12,gpu.Name,2560,1440,Radeon.Release);
        Assert(Calibration.Read(legacy).Samples.Single().Generation=="1","AMD prior calibration compatibility");
        amd.ClassicMode.IsChecked=true;
        Assert(amd.SharePanel.Visibility==Visibility.Collapsed&&amd.ClearProfile.IsEnabled==false,"AMD style isolation");
        amd.RenoMode.IsChecked=true;amd.SilverModel.IsChecked=true;
        Assert(!amd.ClearProfile.IsEnabled,"AMD model isolation");
        amd.SmallModel.IsChecked=true;amd.RadeonFactor.SelectedIndex=1;
        Assert(amd.ClearProfile.IsEnabled&&amd.SampleOutputBox.Visibility==Visibility.Visible&&
            amd.AcceptReading(CaptureStep.Baseline,100)==CaptureCue.Next&&amd.AcceptReading(CaptureStep.Engine,73)==CaptureCue.Next&&
            amd.AcceptReading(CaptureStep.Output,137)==CaptureCue.Saved&&amd.OutputValue.Text==Ui.Get("Performance.Fps",137),"AMD measured output");
        amd.Close();
        var geForce=new MainWindow();
        Assert(geForce.RadeonModes.Visibility==Visibility.Collapsed&&geForce.RadeonOptions.Visibility==Visibility.Collapsed&&
            geForce.RadeonPassLabel.Visibility==Visibility.Collapsed,"Radeon controls hidden on GeForce");
        Assert(geForce.ImportLink.Visibility==Visibility.Collapsed&&geForce.Preset.ToolTip!=null&&geForce.PreSr.ToolTip!=null,"OptiScaler tooltips and no Discord action");
        geForce.Dfc.IsChecked=true;
        Assert(geForce.ImportLink.Visibility==Visibility.Visible&&MainWindow.DiscordPost(Engine.Chicken).EndsWith("/1569410856607817810"),"Chicken post");
        geForce.Turkey.IsChecked=true;
        Assert(geForce.ImportLink.Visibility==Visibility.Visible&&MainWindow.DiscordPost(Engine.Turkey).EndsWith("/1576527513423708261"),"Turkey post");
        geForce.F5.IsChecked=true;
        geForce.ShowGame(limited);
        geForce.ApiBox.SelectedIndex=(int)Api.Vulkan;
        Assert(geForce.CompatibilityHeading.Visibility==Visibility.Visible&&geForce.ReportButton.Visibility==Visibility.Visible&&
            geForce.ApiBox.SelectedIndex==(int)Api.DX12,"GeForce retains reported API restrictions");
        geForce.Close();
        var tuning=new RadeonTuning(false,true,2,75,80);
        var ini=tuning.Configure("[Network]\nModel = CC_SMALL_FP8\n[RenoDX]\nEnabled = 1\n[DlssNr]\nWorkingScale=1.000");
        Assert(ini.Contains("Enabled=0")&&ini.Contains("Model=CC_SILVER_AARDWOLD")&&ini.Contains("NRPasses=2")&&
            ini.Contains("NRIntensity=0.8")&&ini.Contains("NRResolutionScale=0.75")&&ini.Contains("WorkingScale=0.75")&&
            !ini.Contains("CC_SMALL_FP8"),"AMD configuration");
        Assert(GpuDevice.Family(@"PCI\VEN_1002&DEV_7550")==4&&GpuDevice.Family(@"PCI\VEN_1002&DEV_744C")==3&&
            GpuDevice.Family(@"PCI\VEN_1002&DEV_73BF")==0&&GpuDevice.Family(@"PCI\VEN_10DE&DEV_7550")==0,"AMD detection");
        Assert(!Radeon.Supported(blocked,Api.DX12,4)&&!Radeon.Supported(old,Api.DX12,4)&&
            !Radeon.Supported(game,Api.DX12,2)&&!Radeon.Supported(game,Api.OpenGL,4),"AMD gate");
        var hw=new Hardware("AMD Ryzen 7 9800X3D PRIVATE",16,31.8,12);
        ReportProfile? Profile(Game g)=>ReportProfile.Create(g,"RTX 4090 PRIVATE",hw,Engine.Paid16,Api.DX12,2560,1440,1,100,0,3,4,0);
        var profile=Profile(game);
        Assert(profile is {Gpu:"RTX4090",Cpu:"Ryzen7",Ram:32}&&Profile(old)==null&&Profile(blocked)==null,"allowlisted hardware and game");
        var json=JsonSerializer.Serialize(BenchmarkReport.From(profile!,new(90,70,"PRIVATE",235)));
        Assert(!json.Contains("PRIVATE")&&!json.Contains(".exe")&&!json.Contains('\\')&&!json.Contains("Generation"),"no raw strings or paths");
        Assert(new CommunityEstimate(profile!,90,60,180,3).Valid&&!new CommunityEstimate(profile!,90,60,180,2).Valid,"community threshold");
        Assert(EngineSetup.Sources(true).Single().Files.ContainsKey(RuntimePack.Monitor),"Radeon only needs shared benchmark tool");
        Assert(EngineSetup.Sources(false).SelectMany(p=>p.Files.Keys).All(k=>!Regex.IsMatch(k,"nr-host|paid|latewarp",RegexOptions.IgnoreCase)),"no paid or warp package");
        if(quick)return;
        var testRoot=Path.Combine(Scratch!,"engine-import");
        Directory.CreateDirectory(testRoot);
        using(var fixtureZip=new MemoryStream())
        {
            var file=Asset.Text("safe/sub/file.txt","inert");
            var package=new EngineSetup.Package("fixture","test.zip",new(){[file.Target]=file.Hash});
            using(var zip=new System.IO.Compression.ZipArchive(fixtureZip,System.IO.Compression.ZipArchiveMode.Create,true))
            {
                using var entry=zip.CreateEntry("../file.txt").Open();
                entry.Write(file.Bytes!);
            }
            var invalid=package with {Files=new(){[file.Target]="wrong"}};
            try{EngineSetup.Import(invalid,fixtureZip,testRoot,default);Assert(false,"bad digest");}
            catch(InvalidDataException){Assert(!Directory.EnumerateFileSystemEntries(testRoot).Any(),"no invalid import");}
            EngineSetup.Import(package,fixtureZip,testRoot,default);
            var path=Local.In(testRoot,file.Target);
            Assert(Local.Hash(path)==file.Hash&&!File.Exists(Path.Combine(Scratch!,"file.txt")),"only approved path");
            File.WriteAllText(path,"user");
            EngineSetup.Import(package,fixtureZip,testRoot,default);
            Assert(File.ReadAllText(path)=="user","leave existing files intact");
        }
        var turkey=Local.In(Local.Root,"required/"+Library.TurkeyDir+EngineSetup.TurkeyFile);
        if(File.Exists(turkey))
        {
            EngineSetup.ImportLocal(turkey,testRoot,default);
            Assert(library.Hashes.Where(k=>k.Key.StartsWith(Library.TurkeyDir)).All(k=>Local.Hash(Local.In(testRoot,k.Key))==k.Value),"Turkey import");
        }
        foreach(var pkg in EngineSetup.Sources(false).Where(p=>!p.Name.Contains("Lecram")))
        {
            string local=Path.Combine(Local.Root,"required","Packages",Path.GetFileName(pkg.Url));
            if(!File.Exists(local)||pkg.Name is "ShortFuse")continue;
            using var input=File.OpenRead(local);
            EngineSetup.Import(pkg,input,testRoot,default);
            Assert(pkg.Files.All(pair=>Local.Hash(Local.In(testRoot,pair.Key))==pair.Value),"offline import "+pkg.Name);
        }
        if(RuntimePack.External)
        {
            Assert(!RuntimePack.Bundled,"public executable contains metadata only");
            string root=Path.Combine(Scratch!,"repair");
            var missing=RuntimePack.Missing(root,50);
            Assert(missing.Length==33&&RuntimePack.Missing(root,40).Length==32&&
                RuntimePack.Missing(root,0).Length==0&&RuntimePack.Missing(root,0,true).Single()==RuntimePack.Official,
                "vendor-specific runtime requirements");
            using var source=new MemoryStream();
            const string name="Components/Streamline/sl.common.dll";
            var original=Local.In(Local.Lib,name);
            using(var archive=new ZipArchive(source,ZipArchiveMode.Create,true))
            {
                archive.CreateEntryFromFile(original,"required/"+name);
                archive.CreateEntryFromFile(original,"required/../outside.dll");
                var bad=archive.CreateEntry("required/Components/Streamline/sl.dlss.dll");
                using var content=bad.Open();
                content.WriteByte(1);
            }
            source.Position=0;
            using(var archive=new ZipArchive(source,ZipArchiveMode.Read,true))
            {
                try{RuntimePack.Restore(archive,root,["Components/Streamline/sl.dlss.dll"],default);Assert(false,"corrupt repair");}
                catch(InvalidDataException){Assert(!File.Exists(Local.In(root,"Components/Streamline/sl.dlss.dll")),"invalid repair rejected");}
            }
            var app=Directory.CreateDirectory(Path.Combine(root,"app")).FullName;
            File.WriteAllBytes(Path.Combine(root,RuntimePack.ArchiveName),source.ToArray());
            RuntimePack.Recover(root,[name],app,default);
            string recovered=Local.In(root,name);
            Assert(Local.Hash(recovered)==Local.Hash(original)&&!File.Exists(Path.Combine(Scratch!,"outside.dll")),"offline parent ZIP repair");
            File.WriteAllText(recovered,"keep");
            RuntimePack.Recover(root,[name],app,default);
            Assert(File.ReadAllText(recovered)=="keep"&&!RuntimePack.Missing(root,50).Contains(name),"preserve existing files");
            if(File.Exists(Local.In(Radeon.Root,Radeon.Archive(true))))
            {
                var official=Local.In(Local.Lib,RuntimePack.Official);
                RuntimePack.PrepareModels(true,Path.Combine(Scratch!,"unused"));
                Assert(Radeon.ModelsReady()&&Local.Hash(official)==Library.OfficialNR,"AMD models prepared from unchanged external source");
            }
        }
        if(typeof(RuntimePack).Assembly.GetManifestResourceNames().Contains("Pilot.runtime.zip"))
        {
            var dir=Path.Combine(Scratch!,"unpacked");
            Assert(!RuntimePack.Prepare(0,dir)&&!Directory.Exists(dir),"non-RTX skips pack");
            var fetch=RuntimePack.Prepare(20,dir);
            var community=Local.In(dir,RuntimePack.Community);
            Assert(!File.Exists(Local.In(dir,RuntimePack.Official)),"RTX 20 excludes RTX 50 NR");
            Assert(fetch?!File.Exists(community):Local.Hash(community)==Library.CompatNR,"RTX 20 pack");
            if(fetch)
            {
                try{RuntimePack.InstallCommunity(new MemoryStream([1,2,3]),dir);Assert(false,"invalid NR archive");}
                catch(InvalidDataException){Assert(!File.Exists(community),"corrupt download rejected");}
                string archive=Path.Combine(Local.Root,"tools","vendor-check","nvngx_dlssnr_310.9.16-shortfuse.zip");
                if(File.Exists(archive))
                {
                    using var stream=File.OpenRead(archive);
                    RuntimePack.InstallCommunity(stream,dir);
                    Assert(Local.Hash(community)==Library.CompatNR,"verified ShortFuse download");
                }
            }
            foreach(var name in new[]{Library.SDK+"nvngx_dlss.dll",Library.SDK+"nvngx_dlssd.dll",Library.SDK+"nvngx_dlssg.dll",
                "Components/Streamline/sl.interposer.dll","Components/Streamline/sl.dlss_g.dll","Components/ReShade/ReShade64.dll"})
                Assert(Local.Hash(Local.In(dir,name))==library.Hashes[name],"required runtime "+name);
            Assert(!RuntimePack.Prepare(50,dir),"RTX 50 never downloads community NR");
            Assert(Local.Hash(Local.In(dir,RuntimePack.Official))==Library.OfficialNR,"RTX 50 pack");
            foreach(var item in Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories))
            {
                string key=Path.GetRelativePath(dir,item).Replace('\\','/');
                Assert(!key.Contains("latewarp")&&!key.Contains("nr-host")&&!key.Contains("Lecram")&&(!library.Hashes.TryGetValue(key,out var hash)||Local.Hash(item)==hash),"runtime pack "+key);
            }
        }
        foreach(bool x64 in new[]{false,true})
        {
            if(!File.Exists(Local.In(Radeon.Root,Radeon.Archive(x64))))continue;
            using var archive=Radeon.Open(x64);
            var fixture=x64?game with {Reports=[]}:old;
            foreach(var api in new[]{Api.DX9,Api.DX10,Api.DX11,Api.DX12,Api.Vulkan})
            {
                if(!Radeon.Supported(fixture,api,4))continue;
                var assets=Plan.RadeonFiles(archive,x64,api,x64?4:3,tuning).ToList();
                var targets=assets.Select(a=>a.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
                Assert(targets.Count==assets.Count&&targets.Contains("dlssnr_amd.addon"+(x64?"64":"32"))&&
                    targets.Contains("ReShade.ini")&&targets.Contains("ReShadePreset.ini")&&
                    targets.Contains("dxgi.dll")==(api!=Api.Vulkan)&&targets.Contains("d3d9.dll")==(api==Api.DX9)&&
                    targets.Contains("vulkan-1.dll")==(api is Api.DX9 or Api.Vulkan)&&
                    !targets.Any(t=>t.Contains("nvngx")||t.StartsWith("sl.")),"AMD "+api+" "+x64);
                if(api==Api.DX11)
                {
                    // Exercise receipts and rollback without executing an add-on or importing any model weights.
                    var p=new Plan(settings with {Game=fixture,Api=api,Engine=Engine.Amd,Series=0,RadeonSetup=tuning},null){Files=assets};
                    var receipt=Install.Apply(p);
                    Assert(receipt.Complete&&receipt.Engine=="DLSSNR-AMD"&&!p.CanExport&&
                        Install.Read(fixture.Exe)?.Choice?.RadeonSetup==tuning,"AMD receipt");
                    var window=new MainWindow(gpu);
                    window.ShowGame(fixture);
                    Assert(!window.EngineCard.IsEnabled&&!window.Networks.IsEnabled&&window.SilverModel.IsChecked==true&&
                        window.ClassicMode.IsChecked==true&&window.Passes.SelectedIndex==1&&window.Scale.Value==75&&
                        window.Restore.Visibility==Visibility.Visible&&window.RadeonFactor.IsEnabled,"Radeon receipt selection");
                    window.Close();
                    Install.Restore(fixture.Exe);
                    Assert(Install.Read(fixture.Exe)==null&&!File.Exists(Path.Combine(fixture.Folder,"dxgi.dll")),"AMD restore");
                }
            }
        }
    }
}
