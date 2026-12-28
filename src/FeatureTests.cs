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
        var amdWindow=new RadeonWindow(new GpuDevice("AMD Radeon RX 9070 XT",true,4),null);
        Assert(amdWindow.Title.Contains("DLSSNR-AMD")&&amdWindow.FindName("Paid16")==null,"separate AMD UI");
        amdWindow.Close();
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
        if(quick)return;
        if(typeof(RuntimePack).Assembly.GetManifestResourceNames().Contains("Pilot.runtime.zip"))
        {
            var dir=Path.Combine(Scratch!,"unpacked");
            RuntimePack.Prepare(20,dir);
            Assert(Local.Hash(Local.In(dir,RuntimePack.Community))==Library.CompatNR&&!File.Exists(Local.In(dir,RuntimePack.Official)),"RTX 20 pack");
            RuntimePack.Prepare(50,dir);
            Assert(Local.Hash(Local.In(dir,RuntimePack.Official))==Library.OfficialNR,"RTX 50 pack");
            foreach(var item in Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories))
            {
                string key=Path.GetRelativePath(dir,item).Replace('\\','/');
                Assert(!key.Contains("latewarp")&&(!library.Hashes.TryGetValue(key,out var hash)||Local.Hash(item)==hash),"runtime pack "+key);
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
                var assets=Plan.RadeonFiles(archive,x64,api,x64?4:3).ToList();
                var targets=assets.Select(a=>a.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
                Assert(targets.Count==assets.Count&&targets.Contains("dlssnr_amd.addon"+(x64?"64":"32"))&&
                    targets.Contains("ReShade.ini")&&targets.Contains("ReShadePreset.ini")&&
                    targets.Contains("dxgi.dll")==(api!=Api.Vulkan)&&targets.Contains("d3d9.dll")==(api==Api.DX9)&&
                    targets.Contains("vulkan-1.dll")==(api is Api.DX9 or Api.Vulkan)&&
                    !targets.Any(t=>t.Contains("nvngx")||t.StartsWith("sl.")),"AMD "+api+" "+x64);
                if(api==Api.DX11)
                {
                    // Exercise receipts and rollback without executing an add-on or importing any model weights.
                    var p=new Plan(settings with {Game=fixture,Api=api,Engine=Engine.Amd,Series=0},null){Files=assets};
                    var receipt=Install.Apply(p);
                    Assert(receipt.Complete&&receipt.Engine=="DLSSNR-AMD"&&!p.CanExport,"AMD receipt");
                    Install.Restore(fixture.Exe);
                    Assert(Install.Read(fixture.Exe)==null&&!File.Exists(Path.Combine(fixture.Folder,"dxgi.dll")),"AMD restore");
                }
            }
        }
    }
}
