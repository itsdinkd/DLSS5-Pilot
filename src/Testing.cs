using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.IO.Compression;
namespace Dlss5Pilot;

static partial class Testing
{
    static string? root;
    public static string? Scratch=>root;
    public static bool IsFixture(string exe) => root!=null && exe.StartsWith(root+@"\",StringComparison.OrdinalIgnoreCase);
    static int checks;
    static void Assert(bool test,string message)
    {
        checks++;
        if(!test)throw new Exception("Check failed: "+message);
    }
    static string PreviewFolder=>Environment.GetEnvironmentVariable("PILOT_FIXTURE_IMAGES")=="1"?Scratch!:Path.Combine(Local.Root,"tools");
    static void Snap(MainWindow w,string file)
    {
        w.Width=1150; w.Height=849;
        if(IsFixture(w.ExePath.Text))w.ExePath.Text=@"D:\Games\"+Path.GetFileName(w.ExePath.Text);
        var size=new Size(1150,811);
        var view=(FrameworkElement)w.Content;
        view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
        var bmp=new RenderTargetBitmap(1150,811,96,96,PixelFormats.Pbgra32);bmp.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using var output=File.Create(Path.Combine(PreviewFolder,file+".png"));png.Save(output);
    }
    public static void Run(bool quick=false)
    {
        root=Path.Combine(Local.Root,"tools","test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        PrepareLibrary(quick);
        var strings=Path.Combine(root,"strings.json");
        File.WriteAllText(strings,"""{"Tour":{"GameTitle":"My tour","Counter":"{0}"},"Engines":{"Paid16Title":"Alpha custom"}}""");
        Ui.Reload(strings);
        Assert(Ui.Get("Tour.GameTitle")=="My tour"&&Ui.Get("Engines.Paid16Title")=="Alpha custom","Editable tour and engine text");
        Assert(Ui.Problem!=null&&Ui.Get("Tour.Counter",1,14).Contains("14"),"Missing placeholder falls back");
        File.WriteAllText(strings,"{");
        Ui.Reload(strings);
        Assert(Ui.Problem!=null&&Ui.Get("Tour.GameTitle")=="My tour","Invalid JSON retains last good text");
        Ui.Reload();
        var db=new Compatibility();db.Load();
        var lib=new Library();
        Assert(db.Count>=500,"cache");
        Assert(db.Match("Subnautica2-Win64-Shipping.exe").Length>0,"title");
        Assert(db.Match("sp26-cod.exe").Any(r=>r.AC!=""),"anti-cheat metadata");
        if(!quick)foreach(var kv in lib.Hashes)Assert(Local.Hash(Local.In(Local.Lib,kv.Key))==kv.Value,"asset "+kv.Key);
        string Fixture(string dll,string target)
        {
            var f=Local.In(root!,target);Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            File.Copy(dll,f);return f;
        }
        string x64=Path.Combine(Environment.SystemDirectory,"where.exe");
        string x86=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86),"where.exe");
        var exe=Fixture(x64,"Subnautica2/Binaries/Win64/Subnautica2-Win64-Shipping.exe");
        var game=Scanner.Analyze(exe,db);
        var radeonScan=Scanner.Analyze(exe,db,radeon:true);
        Assert(radeonScan.Reports.Length==0&&radeonScan.Api==Api.DX12,"Radeon scans independently of engine reports");
        Assert(game.X64 && game.Dlss && game.Fg && game.Api==Api.DX12,"Subnautica profile");
        var old=Scanner.Analyze(Fixture(x86,"oldgame/DemoOriginal.exe"),db);
        Assert(!old.X64,"x86 architecture");
        var blocked=Scanner.Analyze(Fixture(x64,"testblocked/sp26-cod.exe"),db);
        Assert(blocked.Block!="","blocked title");
        var settings=new Settings(game,Engine.OptiScaler,Api.DX12,true,true,false,true,3,60,75,1,true);
        Plan Build(Settings s)=>Plan.Build(s,lib);
        bool Has(Plan p,string path)=>p.Files.Any(a=>a.Target==path);
        string Content(Plan p,string path)=>Encoding.UTF8.GetString(p.Files.Single(a=>a.Target==path).Bytes!);
        Assert(!Build(settings with {Game=blocked}).CanInstall,"no protected install");
        Assert(!Build(settings with {Api=Api.Unknown}).CanInstall,"unresolved API");
        VerifyNewFeatures(lib,game,old,blocked,settings,quick);
        var p=Build(settings);
        Assert(p.CanInstall,"F5: "+string.Join("|",p.Errors));
        Assert(Has(p,"nvngx.dll_dlssnr.dll")&&Has(p,"dxgi.dll")&&!Has(p,"renodx-mfgunlock.addon64"),"F5 engines");
        string ini=Content(p,"OptiScaler.ini");
        Assert(ini.Contains("RTX40=true")&&ini.Contains("WorkingScale=0.75")&&ini.Contains("Intensity=0.6")&&ini.Contains("Passes=1"),"configuration");
        var generic=game with {Reports=[],Fg=false};
        var simple=settings with {Game=generic,NativeFg=false,Mfg=false,NativeDlss=false};
        var xbox=Path.Combine(root,"Xbox","Content");
        var xb=Path.Combine(xbox,"Subnautica2","Binaries","WinGDK");
        Directory.CreateDirectory(xb);
        string xbExe=Path.Combine(xb,"Subnautica2-WinGDK-Shipping.exe");
        File.WriteAllText(xbExe,"unreadable as a PE");
        File.WriteAllText(Path.Combine(xbox,"MicrosoftGame.config"),"<Game><Identity Name='Fixture' Publisher='Example'/></Game>");
        string manifest=Path.Combine(xbox,"AppxManifest.xml");
        File.WriteAllText(manifest,"<Package xmlns='urn:test'><Identity Name='Fixture' Publisher='Example' ProcessorArchitecture='x64' Version='1.0.0.0'/></Package>");
        var xboxGame=Scanner.Analyze(Path.GetDirectoryName(xbox)!,db);
        Assert(xboxGame.Exe==xbExe&&xboxGame.XboxPackage=="Fixture 1.0.0.0"&&xboxGame.X64&&xboxGame.Api==Api.DX12,"WinGDK folder selection");
        Assert(!xboxGame.RelatedReport || (!xboxGame.Dlss&&!xboxGame.Fg),"Win64 report cannot invent Xbox features");
        Assert(Scanner.Analyze(xb,db).Exe==xbExe&&Scanner.Analyze(xbox,db).Exe==xbExe,"WinGDK selection variants");
        Assert(Build(simple with{Game=xboxGame}).CanInstall,"WinGDK preview");
        var fallback=Build(settings with{Game=xboxGame,Engine=Engine.Turkey});
        Assert(fallback.CanInstall&&Has(fallback,"NAME_AVAILABLE.txt")&&Has(fallback,"version.dll"),"Xbox unverified fallback");
        Assert(!Build(settings with {Api=Api.DX9,NativeFg=false}).CanInstall,"API report filter");
        Assert(game.Reports.Any(r=>r.Features.Contains("Motion")&&r.Mods.Contains("MFG Unlock")),"feature report");
        Assert(MainWindow.Series("NVIDIA GeForce RTX 4090")==40&&MainWindow.Series("RTX 3060")==30&&MainWindow.Series("GTX 1660")==0,"GPU filter");
        Directory.CreateDirectory(Path.Combine(xbox,"EasyAntiCheat"));
        Assert(Scanner.Analyze(xbExe,db).Block!="","WinGDK protection scan");
        File.WriteAllText(manifest,"<Package><Identity Name='Other' ProcessorArchitecture='x64'/></Package>");
        bool mismatch=false;
        try{Scanner.Analyze(xbox,db);}catch(IOException){mismatch=true;}
        Assert(mismatch,"reject mismatched Xbox manifests");
        var generation=Build(simple with {AddFg=true});
        Assert(Has(generation,"OptiScaler/streamline/sl.interposer.dll")&&Content(generation,"OptiScaler.ini").Contains("NativeUpscaler=true"),"FG provider");
        var sf=Build(settings with {Engine=Engine.ShortFuse});
        Assert(sf.CanInstall&&Has(sf,"renodx-dlss.addon64")&&Has(sf,"renodx-mfgunlock.addon64")&&!Has(sf,"OptiScaler.ini"),"ShortFuse");
        var sfOld=Build(simple with {Engine=Engine.ShortFuse,Api=Api.DX9});
        Assert(sfOld.CanInstall&&Has(sfOld,"host64/renodx-dlss.addon64")&&Has(sfOld,"dlss5-feed-helper.addon64")&&!Has(sfOld,"renodx-dlss.addon64"),"isolated ShortFuse");
        var lecram=simple with {Engine=Engine.Lecram};
        var vk=Build(lecram with {Api=Api.Vulkan,NativeDlss=true,Bridge=true});
        Assert(!Has(Build(lecram with {Api=Api.Vulkan,NativeDlss=true}),"dlss5-bridge.addon64"),"native Vulkan");
        Assert(Content(Build(simple with {Api=Api.Vulkan,NativeDlss=true,AddFg=true}),"OptiScaler.ini").Contains("NativeFrameGenerationOnly=true"),"Vulkan FG bridge");
        Assert(ini.Contains("OverrideInterpolationCount=2")&&ini.Contains("FGInput=nofg"),"native MFG does not add a competing FG provider");
        Assert(vk.VkLayer&&Has(vk,"NR-Vulkan/ReShade64.json")&&Has(vk,"dlss5-bridge.addon64")&&!Has(vk,"dxgi.dll"),"Vulkan layer");
        var dx10=Build(lecram with {Api=Api.DX10});
        Assert(dx10.CanInstall&&Has(dx10,"host64/renodx-dlss5.addon64")&&Has(dx10,"dlss5-feed-helper.addon64")&&Has(dx10,"reshade-shaders/Shaders/lumenite_Kernel.fx"),"DX10");
        var oldDx9=Build(lecram with {Game=old,Api=Api.DX9});
        Assert(oldDx9.CanInstall&&Has(oldDx9,"host64/renodx-dlss5.addon64")&&Has(oldDx9,"dlss5-feed.addon32")&&Has(oldDx9,"d3d9.dll"),"DX9");
        var oldFg=Build(lecram with {Game=old,Api=Api.DX9,Mfg=true});
        Assert(oldFg.CanInstall&&oldFg.VkLayer&&Has(oldFg,"MFGUnlock-Helper64/MFGUnlockHelper64.exe"),"x86 FG");
        Assert(!Build(lecram with {Api=Api.DX10,AddFg=true}).CanInstall,"DX10 FG refused");
        if(!lib.Dfc7&&lib.ChickenFiles.Length==0)
        {
            Assert(!Build(simple with{Engine=Engine.Chicken}).CanInstall,"missing Chicken");
            // Synthetic archive tests only. No fixture is ever loaded or written to the component library.
            string zipfile=Path.Combine(root,"fixture.zip");
            using(var z=ZipFile.Open(zipfile,ZipArchiveMode.Create))
            {
                foreach(var n in new[]{"deep-fried-chicken.addon64","deep-fried-chicken-nvngx.dll"})
                    z.CreateEntryFromFile(Path.Combine(Environment.SystemDirectory,"version.dll"),"fixture/"+n);
                using var cfg=new StreamWriter(z.CreateEntry("fixture/deep-fried-chicken.cfg").Open());cfg.Write("test");
            }
            lib.ImportChicken(zipfile);
        }
        var dfc=Build(simple with {Engine=Engine.Chicken,AddFg=true});
        var installs=new List<Plan>{p,sf,oldDx9,vk};
        if(lib.Dfc7)
        {
            Assert(dfc.CanInstall&&Has(dfc,"DeepFriedChicken/nvngx_dlssnr.dll")&&Has(dfc,"deep-fried-chicken-nvsdk64.dll")&&Has(dfc,"deep-fried-chicken-present-support.dll")&&Has(dfc,"nvngx_dlssg.dll")&&!Has(dfc,"dlss5-feed-helper.addon64"),"Chicken 7 "+string.Join(" | ",dfc.Errors));
            Assert(Content(dfc,"deep-fried-chicken.cfg").Contains("experimental_fg2x_enabled=1")&&!dfc.CanExport,"Chicken FG");
            var dx10Chicken=Build(simple with {Game=old,Engine=Engine.Chicken,Api=Api.DX10,Mfg=true});
            Assert(dx10Chicken.CanInstall&&Has(dx10Chicken,"dfc-helper64.exe")&&Has(dx10Chicken,"deep-fried-chicken.addon32")&&!Has(dx10Chicken,"dlss5-feed.addon32")&&Content(dx10Chicken,"deep-fried-chicken.cfg").Contains("experimental_fg_multiplier=3"),"Chicken x86");
            var d9=Build(dx10Chicken.S with {Api=Api.DX9});
            Assert(d9.Files.Single(x=>x.Target=="d3d9.dll").Source=="Components/ReShade/ReShade32.dll"&&!Has(d9,"dgVoodoo.conf"),"DFC no wrapper");
            var nativeChicken=Build(settings with {Engine=Engine.Chicken});
            Assert(Has(nativeChicken,"renodx-mfgunlock.addon64")&&Content(nativeChicken,"deep-fried-chicken.cfg").Contains("experimental_fg2x_enabled=0"),"one Chicken FG");
            installs.AddRange([dfc,dx10Chicken]);
        }
        else Assert(dfc.CanInstall&&Has(dfc,"host64/deep-fried-chicken-nvngx.dll")&&Has(dfc,"dlss5-feed-helper.addon64")&&!Has(dfc,"dlss5-bridge.addon64"),"DFC");
        var turkey=Build(simple with {Game=old,Engine=Engine.Turkey,Api=Api.DX9,Mfg=true});
        Assert(turkey.CanInstall&&turkey.VkLayer&&Has(turkey,"host64/nvngx_dlssnr.dll")&&Has(turkey,"host64/nvngx_dlssg.dll")&&Has(turkey,"host64/stuffed-turkey-host64.exe")&&Has(turkey,"stuffed-turkey.addon32")&&!Has(turkey,"dxgi.dll")&&!Has(turkey,"host64/stuffed-turkey.addon64"),"Turkey x86 layout");
        Assert(turkey.Files.Single(f=>f.Target=="d3d9.dll").Source.Contains("TurkeyVK/x86"),"TurkeyVK x86");
        var t64=Build(simple with {Engine=Engine.Turkey});
        foreach(var platform in new[]{old,generic})
        {
            var turkeyVk=Build(simple with {Game=platform,Engine=Engine.Turkey,Api=Api.Vulkan});
            var vk9=Build(simple with {Game=platform,Engine=Engine.Turkey,Api=Api.DX9});
            string layer="NR-Vulkan/ReShade"+(platform.X64?"64":"32")+".json";
            Assert(turkeyVk.CanInstall&&turkeyVk.VkLayer&&Has(turkeyVk,layer)&&!Has(turkeyVk,"dxgi.dll")&&!Has(turkeyVk,"d3d9.dll"),"native Turkey Vulkan");
            Assert(vk9.CanInstall&&vk9.VkLayer&&Has(vk9,layer)&&!Has(vk9,"dxgi.dll")&&vk9.Files.Single(f=>f.Target=="d3d9.dll").Source.Contains(platform.X64?"TurkeyVK/x64":"TurkeyVK/x86"),"TurkeyVK translation");
        }
        Assert(Has(t64,"DLLs-SideDish/nvngx.dll")&&Has(t64,"DLLs-SideDish/nvngx_dlssnr.dll")&&!Has(t64,"winmm.dll")&&!Has(t64,"DLLs-SideDish/nvngx_dlssg.dll")&&Has(t64,"reshade-shaders/Shaders/TurkeyMotion.fx"),"Turkey x64 NR only");
        Assert(!Build(settings with {Api=Api.Vulkan,Engine=Engine.Turkey}).CanInstall,"Turkey native Vulkan MFG override");
        var hs0=simple with {Engine=Engine.HsfOnly,Api=Api.DX9,Game=old,AddFg=true};
        var hs=Build(hs0);
        Assert(hs.CanInstall&&!hs.CanExport&&Has(hs,"d3d9.dll")&&Has(hs,"hsf.addon32")&&!Has(hs,"hsf.addon64")&&Has(hs,"HSF_streamline/hsf-dlssg-helper64.exe")&&Has(hs,"HSF_streamline/docs/LICENSE.txt")&&Has(hs,lib.Launchpad?"reshade-shaders/Shaders/MartysMods_LAUNCHPAD.fx":"reshade-shaders/Shaders/lumenite_Kernel.fx")&&!Has(hs,"nvngx_dlssnr.dll"),"HSF standalone "+string.Join("/",hs.Errors));
        Assert(Content(hs,"HSF.ini").Contains("DlssgFrames=1")&&Content(hs,"HSF.ini").Contains("MfgUnlock=0"),"HSF FG only");
        Assert(Has(hs,"HSF_anr/Apex Neural Rendering FG/dlssg/nvngx_dlssg.dll")&&
            !hs.Files.Any(a=>a.Target.StartsWith("HSF_anr/")&&a.Target.Contains("install")),"ANR provider without installers");
        var withHs=lecram with {Hsf=true,NativeDlss=true,Mfg=true,Multiplier=6};
        var h6=Build(withHs);
        Assert(h6.CanInstall&&Has(h6,"hsf.addon64")&&Has(h6,"renodx-dlss5.addon64")&&!Has(h6,"renodx-mfgunlock.addon64")&&!Has(h6,"reshade-shaders/Shaders/lumenite_Kernel.fx")&&Content(h6,"HSF.ini").Contains("DlssgFrames=5")&&Content(h6,"HSF.ini").Contains("Reflex2=0"),"HSF 6x on DLSS");
        var hsSf=Build(withHs with {Engine=Engine.ShortFuse,NativeDlss=false,Api=Api.Vulkan,Game=old});
        Assert(hsSf.CanInstall&&Has(hsSf,"host64/renodx-dlss.addon64")&&Has(hsSf,"hsf.addon32")&&hsSf.VkLayer&&!Has(hsSf,"dxgi.dll")&&Content(hsSf,"NR-Feeder.ini").Contains(lib.Launchpad?"MartysMods_Launchpad":"Lumenite_Kernel"),"HSF Feeder Vulkan");
        foreach(var engine in new[]{Engine.OptiScaler,Engine.Chicken,Engine.Turkey})
            Assert(!Build(withHs with {Engine=engine,Multiplier=3}).CanInstall,"HSF conflict "+engine);
        var alt=Build(withHs with {Engine=Engine.ShortFuse,NativeFg=true,FrameWarp=true});
        Assert(!alt.CanInstall&&!Has(alt,"HSF_streamline/"+Plan.WarpDll),"isolated fixture has no Latewarp runtime");
        Assert(!Has(h6,"HSF_streamline/"+Plan.WarpDll),"no unrequested warp");
        foreach(var e in new[]{Engine.Paid15,Engine.Paid16})
        {
            Assert(lib.Paid.Has(e),"required paid fixture "+e);
            var paid=Build(settings with {Engine=e,Mfg=false});
            var altReport=game.Reports.First() with {Api=Api.DX12,Unlock=false,Unlocker=true};
            var both=game with {Reports=[altReport,altReport with {Unlock=true}]};
            var reno=Build(settings with {Game=both,Engine=e});
            foreach(int factor in new[]{5,6})
            {
                var nativePlan=Build(settings with {Game=both,Engine=e,Multiplier=factor});
                Assert(nativePlan.CanInstall&&Content(nativePlan,"ReShade.ini").Contains("ForceMultiplier="+factor),"Paid native MFG "+factor);
                var nrPlan=Build(simple with {Engine=e,Series=40,Mfg=true,Multiplier=factor});
                Assert(nrPlan.CanInstall&&Content(nrPlan,"ReShade.ini").Contains("NRFrameGenMultiplier="+(factor-2)),"Paid 40 NR MFG "+factor);
            }
            Assert(reno.CanInstall&&Has(reno,"renodx-mfgunlock.addon64")&&!Has(reno,"version.dll")&&!Content(reno,"ReShade.ini").Contains("NRFrameGen"),"prefer 2.1.1 alongside native FG");
            Assert(!UnlockChoice.For(generic,Api.DX12).Reported&&!UnlockChoice.For(both,Api.Vulkan).Reported,"missing mod or different API");
            var relatedChoice=UnlockChoice.For(both with {RelatedReport=true},Api.DX12);
            Assert(relatedChoice.Reported&&relatedChoice.Related&&!relatedChoice.Dash,"related report retains successful mod evidence");
            if(File.Exists(Path.Combine(Local.Lib,"MFG","MFGUnlocker-v1.8.2.zip")))
            {
                var dash=Build(settings with {Game=game with {Reports=[altReport]},Engine=e});
                Assert(dash.CanInstall&&!Has(dash,"renodx-mfgunlock.addon64")&&dash.Files.Any(f=>f.Source.EndsWith("/MFGUnlocker.dll"))&&!Has(dash,"RTXMFG-Streamline/sl.interposer.dll"),"alternate only");
            }
            Assert(!Build(settings with {Engine=e,AddFg=true,Mfg=false}).CanInstall,"Reject NR FG on native FG");
            var replacement=Build(simple with {Engine=e,AddFg=true,Mfg=false});
            Assert(replacement.CanInstall&&Content(replacement,"ReShade.ini").Contains("NRFrameGen=1")&&
                replacement.Files.Any(a=>a.Target.EndsWith("sl.dlss_g.dll")),"Paid NR replacement FG");
            var multiNr=Build(simple with {Engine=e,Series=50,Mfg=true,Multiplier=6});
            Assert(multiNr.CanInstall&&Content(multiNr,"ReShade.ini").Contains("NRFrameGenMultiplier=4"),"Paid NR MFG");
            Assert(paid.CanInstall&&!paid.CanExport&&Has(paid,"dlss5-nr-host/nr-host64.exe")&&!Has(paid,"dlss5-feed.addon64")&&!paid.Files.Any(a=>a.Target.EndsWith(Plan.WarpDll)),"paid NR layout "+string.Join(" ",paid.Errors));
            Assert(!Build(withHs with {Engine=e}).CanInstall,"no HSF in paid NR");
            if(e==Engine.Paid16)
            {
                var warpPlan=Build(simple with {Engine=e,FrameWarp=true,Api=Api.Vulkan,NativeFg=true});
                Assert(warpPlan.CanInstall&&!warpPlan.S.FrameWarp&&!warpPlan.Files.Any(a=>a.Target.Contains("latewarp"))&&!Content(warpPlan,"ReShade.ini").Contains("NRFrameWarp"),"Vulkan v16");
                installs.Add(warpPlan);
            }
            installs.Add(paid);
        }
        Assert(!Build(withHs with {Api=Api.DX10}).CanInstall,"HSF DX10 refused");
        Assert(!Build(withHs with {Api=Api.DX11,FrameWarp=true}).CanInstall,"Frame Warp API");
        Assert(!Build(withHs with {NativeDlss=false,FrameWarp=true}).CanInstall,"Frame Warp requires DLSS");
        Assert(!Build(withHs with {FrameWarp=true,Game=game with {ReLimiter=true}}).CanInstall,"Frame Warp ReLimiter conflict");
        string invalid=Fixture(x64,"warp/nvngx_latewarp.dll");
        Assert(!Build(withHs with {FrameWarp=true,WarpFile=invalid}).CanInstall,"wrong Warp DLL");
        installs.AddRange([turkey,t64,hs,h6,hsSf]);
        foreach(var api in Enum.GetValues<Api>().Skip(1))
        foreach(var engine in Enum.GetValues<Engine>().Where(e=>e!=Engine.Amd))
        foreach(var fg in new[]{false,true})
        foreach(var multi in new[]{false,true})
        foreach(var x in new[]{old,generic})
        {
            var q=Build(simple with {Game=x,Api=api,Engine=engine,AddFg=fg,Mfg=multi});
            bool valid=engine switch{
                Engine.Turkey=>api is not (Api.DX10 or Api.OpenGL),
                Engine.Paid15 or Engine.Paid16=>(!(fg||multi)||x.X64&&(api==Api.DX12||multi&&api is Api.DX11 or Api.Vulkan)),
                Engine.HsfOnly=>!(api==Api.OpenGL&&multi)&&(fg||multi)&&api!=Api.DX10&&(x.X64||api!=Api.DX12),
                Engine.Chicken when lib.Dfc7=>api!=Api.OpenGL||!(fg||multi),
                _=>!(fg||multi)||api is Api.DX9 or Api.DX11||(x.X64 && api is Api.DX12 or Api.Vulkan)
            };
            Assert(q.CanInstall==valid,"matrix "+api+" "+engine+" "+string.Join(" | ",q.Errors));
            if(!q.CanInstall)continue;
            Assert(q.Files.Count(f=>f.Target.EndsWith("nvngx_dlssnr.dll"))==(engine==Engine.HsfOnly?0:1),"one runtime");
            Assert(q.Files.All(f=>!f.Target.Contains("..")),"relative destinations");
        }
        var snap=new MainWindow();snap.GpuTitle.Text="RTX 4090   ·   Driver 617.42";
        Snap(snap,"empty");
        Assert(snap.ApiBox.IsEnabled,"API preview without a game");
        snap.Turkey.IsChecked=true;
        snap.ApiBox.SelectedIndex=(int)Api.DX10;
        Assert(!snap.Turkey.IsEnabled&&!snap.HsfOnly.IsEnabled&&snap.Turkey.IsChecked==false&&snap.Sf.IsEnabled&&snap.F5.IsEnabled,"DX10 filters and switches selection");
        Assert(MainWindow.GetRouteBadge(snap.Sf)=="Experimental"&&MainWindow.GetRouteBadge(snap.F5)=="Experimental"&&MainWindow.GetRouteBadge(snap.Lc)=="Experimental","unverified DX10 combinations");
        Snap(snap,"api-preview");
        foreach(var engine in Enum.GetValues<Engine>().Where(e=>e!=Engine.Amd))
        foreach(var api in Enum.GetValues<Api>().Skip(1))
        foreach(var bits in new bool?[]{null,false,true})
        {
            var (badge,reason)=Routes.For(engine,api,bits);
            bool documented=engine switch
            {
                Engine.Paid15 or Engine.Paid16=>bits==false||api is Api.DX9 or Api.DX10 or Api.OpenGL,
                Engine.Turkey=>api==Api.DX9||bits==false&&api is Api.DX11 or Api.DX12 or Api.Vulkan,
                Engine.Chicken=>bits==false,
                _=>false
            };
            Assert((badge==Route.Helper)==documented,"helper evidence "+engine+" "+api+" "+bits);
            if(badge!=Route.Direct)Assert(reason!=null&&Ui.Get("Routes."+reason).Length>0,"route explanation");
        }
        Assert(Routes.For(Engine.Lecram,Api.DX12,true,false).Badge==Route.Experimental&&
            Routes.For(Engine.Lecram,Api.DX12,true,true).Badge==Route.Direct&&
            Routes.For(Engine.Lecram,Api.Vulkan,true,true,bridge:true).Badge==Route.Experimental&&
            Routes.For(Engine.Chicken,Api.DX11,false,chicken7:false).Badge==Route.Experimental,"engine-specific paths");
        var tip=new ToolTip{Content=snap.F5.ToolTip};
        tip.Measure(new Size(500,500));
        tip.Arrange(new Rect(tip.DesiredSize));tip.UpdateLayout();
        Assert(tip.Template?.FindName("TipSurface",tip) is Border&&tip.ActualWidth<=380&&tip.ActualHeight>50,"Themed wrapping tooltip");
        var preview=new RenderTargetBitmap((int)Math.Ceiling(tip.ActualWidth),(int)Math.Ceiling(tip.ActualHeight),96,96,PixelFormats.Pbgra32);
        preview.Render(tip);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(preview));
        using(var stream=File.Create(Path.Combine(PreviewFolder,"tooltip.png")))encoder.Save(stream);
        snap.ApiBox.SelectedIndex=(int)Api.OpenGL;
        Assert(snap.HsfOnly.IsEnabled&&!snap.Turkey.IsEnabled&&MainWindow.GetRouteBadge(snap.HsfOnly)=="Experimental","OpenGL filters");
        snap.ApiBox.SelectedIndex=0;
        Assert(snap.Turkey.IsEnabled&&MainWindow.GetRouteBadge(snap.Sf)=="Direct","reset routes");
        snap.F5.IsChecked=true;
        foreach(var option in new[]{snap.Sf,snap.Lc,snap.Dfc,snap.Turkey,snap.HsfOnly,snap.Paid15,snap.Paid16,snap.F5})
        {
            option.IsChecked=true;
            ((FrameworkElement)snap.Content).UpdateLayout();
            Assert(option.IsChecked==true&&!snap.Submit.IsEnabled,"Switch without game: "+option.Name);
            Assert(snap.GenCard.Visibility==Visibility.Visible&&snap.FeatureTags.Children.Count>=3,"Generation and guide visible");
            if(option==snap.Paid16)
            {
                Snap(snap,"nr-generation");
                snap.Page.ScrollToBottom();Snap(snap,"nr-guide");snap.Page.ScrollToTop();
            }
        }
        Assert(Program.Report(new Exception(""),"fixture").Contains("0x")&&File.Exists(Path.Combine(Local.State,"errors.log")),"Blank exception logged");
        snap.ShowWelcome();
        Snap(snap,"welcome");
        Assert(!snap.Surface.IsEnabled&&!snap.AllowDrop,"Welcome blocks interaction");
        snap.StartTour.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(snap.Guide.Visibility==Visibility.Visible&&snap.Surface.IsEnabled&&snap.AllowDrop,"Welcome starts tour");
        snap.EndGuide(snap,new RoutedEventArgs());
        snap.ShowGame(game);snap.MFG.IsChecked=true;snap.Factor.SelectedIndex=1;
        Snap(snap,"configured");
        Assert(FrameEstimate.For(90,3,1,3).Average>FrameEstimate.For(90,3,2,3).Average,"Pass time accumulates");
        Assert(FrameEstimate.For(90,3,0,3).Output==270,"HSF skips NR");
        Assert(FrameEstimate.For(40,0,0,1).Suggest(144,true,true,4)==1,"Low base avoids generation");
        Assert(FrameEstimate.For(80,0,0,1).Suggest(144,false,true,4)==3,"Skip unavailable 2x");
        snap.AdvancedButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        snap.Page.ScrollToBottom();
        Snap(snap,"performance");
        snap.AdvancedButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        snap.Page.ScrollToTop();
        snap.Paid16.IsChecked=true;
        Assert(!snap.FG.IsEnabled&&snap.MFG.IsEnabled&&snap.MFG.IsChecked==false&&snap.UnlockStatus.Visibility==Visibility.Visible,"RTX 40 unlock offered");
        snap.MFG.IsChecked=true;
        snap.MFG.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(snap.Factor.IsEnabled&&snap.Submit.IsEnabled,"Reported MFG selection");
        Snap(snap,"paid-unlock");
        Assert(snap.Factor.Items.Count==4,"Paid RTX 40 shows 3x through 6x");
        snap.Factor.SelectedIndex=3;
        string trace="Application,ProcessID,SwapChainAddress,FrameType,TimeInMs,MsBetweenDisplayChange\n"+
            string.Join("\n",Enumerable.Range(0,1001).Select(i=>$"Test.exe,47,main,Application,{i*20},20\nOther.exe,48,main,Application,{i*10},10"))+
            "\nTest.exe,47,secondary,Application,20000,20";
        Assert(PresentCapture.Parse(trace,47,CaptureStep.Baseline)==50,"Process and chain filtered");
        Assert(PresentCapture.Parse(trace.Replace(",20\nOther",",18\nOther"),47,CaptureStep.Output)>55,"Use display timing for output");
        try{PresentCapture.Parse(trace.Replace(",Application,",",Generated,"),47,CaptureStep.Engine);Assert(false,"reject generated");}
        catch(CaptureFailure e){Assert(e.Message=="DisableFg","Generated frames rejected");}
        try{PresentCapture.Parse(trace,49,CaptureStep.Engine);Assert(false,"wrong process");}
        catch(CaptureFailure e){Assert(e.Message=="TooShort","Missing target rejected");}
        Assert(snap.BenchButton.IsEnabled&&snap.BenchButton.ToolTip!=null,"Benchmark tooltip");
        Assert(snap.SharePanel.Visibility==Visibility.Collapsed,"no upload before capture");
        foreach(var cue in Enum.GetValues<CaptureCue>())
        {
            var wav=MainWindow.CueWave(cue);
            Assert(wav.AsSpan(0,4).SequenceEqual("RIFF"u8)&&BitConverter.ToInt32(wav,40)==wav.Length-44,"Capture sound format "+cue);
        }
        Assert(snap.AcceptReading(CaptureStep.Baseline,100)==CaptureCue.Next,"Baseline signals next step");
        Assert(snap.AcceptReading(CaptureStep.Engine,72)==CaptureCue.Next,"Engine signals next step");
        Assert(snap.BaseRate.Value!=100,"Incomplete capture not saved");
        Assert(snap.AcceptReading(CaptureStep.Output,309)==CaptureCue.Saved,"Last step signals save");
        Assert(snap.SharePanel.Visibility==Visibility.Visible&&snap.ExportReport.IsEnabled,"report offered on completed capture");
        Assert(snap.AverageValue.Text.Contains("72")&&snap.OutputValue.Text.Contains("309"),"Auto-save matched readings");
        snap.ClearProfile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        snap.ClearProfile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        snap.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        foreach(int rate in new[]{70,90,71})
        {
            snap.SampleBase.Text="100";snap.SampleEngine.Text=rate.ToString();snap.SampleOutput.Text="318";
            snap.SaveRun.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Assert(snap.SharePanel.Visibility==Visibility.Collapsed,"manual readings are not submissions");
        Assert(snap.AverageValue.Text.Contains("71")&&snap.OutputValue.Text.Contains("318"),"Median and output");
        snap.Page.ScrollToBottom();
        Snap(snap,"calibration");
        snap.Page.ScrollToTop();
        snap.BaseRate.Value=120;
        Assert(snap.AverageValue.Text.Contains("81")&&snap.OutputValue.Text.Contains("361"),"Project paired frame costs and generation yield");
        snap.ResumeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        snap.Factor.SelectedIndex=2;
        Assert(!snap.OutputValue.Text.Contains("318"),"Multiplier-specific output");
        snap.Paid15.IsChecked=true;
        Assert(snap.BaseRate.Value==90,"Engine profile isolation");
        snap.Paid16.IsChecked=true;
        Assert(snap.BaseRate.Value==100&&snap.AverageValue.Text.Contains("71"),"Restore saved game profile");
        snap.ClearProfile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        snap.ClearProfile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(snap.BaseRate.Value==90,"Clear calibration");
        snap.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        snap.BaseRate.Value=165;
        snap.MeasuredCost.Value=5;
        Assert(snap.OutputBadge.Visibility==Visibility.Visible,"Engine output below target");
        snap.BaseRate.Value=128;
        Assert(snap.OutputBadge.Visibility==Visibility.Visible,"Baseline already below target");
        snap.BaseRate.Value=193;
        snap.MeasuredCost.Value=2.64;
        Assert(snap.OutputBadge.Visibility==Visibility.Visible&&snap.OutputValue.Text.Contains("128"),"193 FPS baseline, 128 output");
        snap.Page.ScrollToBottom();Snap(snap,"target-gap");snap.Page.ScrollToTop();
        snap.BaseRate.Value=260;
        snap.MeasuredCost.Value=2.64;
        Assert(snap.OutputBadge.Visibility==Visibility.Collapsed,"Higher output meets target");
        snap.BaseRate.Value=193;
        snap.MeasuredCost.Value=2.64;
        snap.MFG.IsChecked=true;snap.MFG.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(snap.OutputBadge.Visibility==Visibility.Collapsed,"Generation ceiling counts toward output");
        Assert(snap.BaseRate.ToolTip!=null,"Base FPS help");
        snap.ShowGame(game with {Reports=[game.Reports.First() with {Api=Api.DX12,Unlock=false,Unlocker=true}]});
        snap.Paid16.IsChecked=true;
        Assert(snap.Factor.Visibility==Visibility.Collapsed,"In-game only alternate hides multiplier");
        snap.ShowGame(xboxGame);
        Assert(snap.MeasuredCost.Value==0&&snap.BaseRate.Value==90,"New game resets calibration");
        foreach(var tile in new[]{snap.Paid15,snap.Paid16})
        {
            tile.IsChecked=true;
            Assert(!snap.FG.IsEnabled&&!snap.FrameWarp.IsEnabled,"Native FG and no manual Warp");
            Assert(snap.LecramWarp.Visibility==(tile==snap.Paid16?Visibility.Visible:Visibility.Collapsed)&&!snap.LecramWarp.IsEnabled,"v16 automatic Warp indicator");
            var choice=UnlockChoice.For(xboxGame,Api.DX12);
            Assert(choice.Reported&&!choice.Dash&&snap.UnlockStatus.Text==choice.Status&&snap.MFG.IsEnabled,"Subnautica 2 DX12 unlock on "+tile.Name);
        }
        Snap(snap,"xbox-unlock");
        snap.ShowGame(generic);
        Assert(snap.MFG.IsEnabled&&snap.UnlockStatus.Text==Ui.Get("Unlock.Untested",Ui.Get("Unlock.Preferred")),"Experimental MFG remains selectable");
        snap.ShowGame(game);
        snap.F5.IsChecked=true;snap.MFG.IsChecked=true;
        snap.Lc.IsChecked=true;Assert(snap.OptiSettings.Visibility==Visibility.Collapsed,"hidden controls");
        Snap(snap,"lecram");
        var demo=Scanner.Analyze(Fixture(x64,"preview/OfflineDemo.exe"),db) with {Api=Api.DX12,Dlss=true};
        snap.ShowGame(demo);snap.Hsf.IsChecked=true;snap.MFG.IsChecked=true;
        snap.Factor.SelectedIndex=0;snap.ApiBox.SelectedIndex=3;snap.ApiBox.SelectedIndex=4;
        Assert(snap.Factor.Items.Count==5&&snap.FrameWarp.IsEnabled&&!snap.MFG.IsEnabled&&snap.MFG.IsChecked==true,"HSF settings visible");
        snap.Factor.SelectedIndex=2;Snap(snap,"hsf");
        snap.Dfc.IsChecked=true;
        Assert(snap.Hsf.IsChecked==false&&snap.Factor.Items.Count==2&&!snap.FrameWarp.IsEnabled,"HSF cleared on engine change");
        snap.ShowGame(old);snap.Turkey.IsChecked=true;snap.ApiBox.SelectedIndex=1;Snap(snap,"turkey");
        Assert(snap.TurkeyScaling.Visibility==Visibility.Visible,"Turkey scaling comparison");
        snap.Page.ScrollToBottom();Snap(snap,"turkey-guide");snap.Page.ScrollToTop();
        snap.ShowGame(game);snap.Sf.IsChecked=true;snap.Hsf.IsChecked=true;snap.ApiBox.SelectedIndex=4;snap.Hsf.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Snap(snap,"replacement");
        snap.StartGuide();
        var first=snap.GuideTitle.Text;
        Assert(!snap.BackTour.IsEnabled,"Back disabled at start");
        snap.NextGuide(snap,new RoutedEventArgs());
        Assert(snap.BackTour.IsEnabled,"Back enabled on second card");
        Snap(snap,"tour");
        snap.BackTour.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(!snap.BackTour.IsEnabled&&snap.GuideTitle.Text==first,"Back restores first card");
        for(int i=0;i<14;i++)snap.NextGuide(snap,new RoutedEventArgs());
        Assert(snap.GuideTitle.Text==Ui.Get("Tour.BaseTitle"),"Base FPS tour step");
        Snap(snap,"base-tour");
        for(int i=14;i<20;i++)snap.NextGuide(snap,new RoutedEventArgs());
        Assert(snap.Guide.Visibility==Visibility.Collapsed,"tour completion");
        Assert(MainWindow.ReportUrl(game.Reports[0]).Contains("game=subnautica2_win64_shipping-dx12"),"direct link");
        Assert(MainWindow.KnownIssue(Engine.Paid16,game with{Exe=Path.Combine(root,"RDR2.exe"),Reports=[]},Api.DX12,false).Contains("Vulkan"),"issue by executable");
        Assert(MainWindow.KnownIssue(Engine.Paid16,game,Api.DX12,true).Contains("Turn limit"),"warp advice");
        Assert(Content(turkey,"ReShade.ini").Contains("pass1.stage=before_framegen"),"stage");
        if(!quick)
        {
        var backup=Path.Combine(game.Folder,"player.save");
        File.WriteAllText(backup,"unchanged");
        File.WriteAllText(Path.Combine(game.Folder,"dxgi.dll"),"unmanaged");
        Assert(!Build(settings).CanInstall,"existing loader");
        File.Delete(Path.Combine(game.Folder,"dxgi.dll"));
        var bad=Build(settings with {Engine=Engine.ShortFuse});
        bad.Files.Insert(0,Asset.Text("abort/subfolder.ini","ok"));
        bad.Files.Insert(1,Asset.Text("abort/bad.ini","bad") with {Hash="1234"});
        bool threw=false;
        try {Install.Apply(bad);} catch(IOException){threw=true;}
        Assert(threw && !Directory.Exists(Path.Combine(game.Folder,"abort"))&&Install.Read(game.Exe)==null,"rollback on bad hash");
        string package=Install.Export(sf);
        Assert(File.Exists(Path.Combine(package,"files","renodx-dlss.addon64")) && File.Exists(Path.Combine(package,"Package.txt")) && !File.Exists(Path.Combine(game.Folder,"dxgi.dll")),"private export");
        foreach(var q in installs)
        {
            Console.WriteLine("Testing "+q.S.Label+" "+q.S.Api+" ("+q.Files.Count+" files)");
            var r=Install.Apply(q);
            Assert(Install.Read(r.Exe)!.Complete,"commit");
            if(q.S.Paid)
                Assert(File.ReadAllText(Local.In(q.S.Game.Folder,Host))==Marker(q.S.Engine,Host),"installed inert host "+q.S.Engine);
            string diagnostic=Install.Diagnostics(r);
            Assert(diagnostic.Contains("All managed"),"verified");
            bool only=q.S.Engine==Engine.HsfOnly;
            Assert(diagnostic.Contains("No fresh")&&diagnostic.Contains(only?"HSF only":"Awaiting evidence"),"no false positive");
            string log=Path.Combine(q.S.Game.Folder,"ReShade.log");
            File.WriteAllText(log,"DLSS5 Generic: inline feature 18 evaluation succeeded (count=1)");
            Assert(Install.Diagnostics(r).Contains("Successful Neural Rendering evaluation recorded")!=only,"rendering evidence");
            File.Delete(log);
            var path=Path.Combine(q.S.Game.Folder,Has(q,"ReShade.ini")?"ReShade.ini":"OptiScaler.ini");
            File.AppendAllText(path,";test");
            Assert(Install.Restore(r.Exe).Contains("Preserved 1"),"edited settings preserved");
            Assert(!File.Exists(path)&&!File.Exists(Install.RecordFile(r.Exe)),"uninstalled");
        }
        Assert(File.ReadAllText(backup)=="unchanged","unrelated save");
        }
        Console.WriteLine($"{checks} checks passed.");
        // Only the fixture files created above, under a freshly generated workspace folder.
        foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
            if(IsFixture(file)) File.Delete(file);
        foreach(string dir in Directory.GetDirectories(root,"*",SearchOption.AllDirectories).OrderByDescending(d=>d.Length))
            if(IsFixture(dir))Directory.Delete(dir,false);
        Directory.Delete(root,false);
    }
}
