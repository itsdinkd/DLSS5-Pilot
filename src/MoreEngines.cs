namespace Dlss5Pilot;

partial class Plan
{
    // ReShade's bitness always follows the executable, even if an add-on runs a 64-bit helper.
    Ini ReShade(Api api)
    {
        string name=S.Game.X64?"ReShade64":"ReShade32";
        VkLayer=api==Api.Vulkan;
        if(VkLayer)
        {
            C("ReShade/"+name+".dll","NR-Vulkan/"+name+".dll");
            C("ReShade/"+name+".json","NR-Vulkan/"+name+".json");
            Notes.Add(Ui.Get("MoreEngines.UseLaunchVulkanForThe"));
        }
        else C("ReShade/"+name+".dll",api switch{Api.DX9=>"d3d9.dll",Api.OpenGL=>"opengl32.dll",_=>"dxgi.dll"});
        Modules.Add(Ui.Get("MoreEngines.ReShade68")+(VkLayer?Ui.Get("MoreEngines.VulkanLayer"):S.Game.X64?Ui.Get("MoreEngines.64Bit"):Ui.Get("MoreEngines.32Bit")));
        var rs=new Ini();
        rs.Set("ADDON","AddonPath",@".\");
        rs.Set("GENERAL","EffectSearchPaths",@".\reshade-shaders\Shaders");
        rs.Set("GENERAL","TextureSearchPaths",@".\reshade-shaders\Textures");
        return rs;
    }

    public static string HsfIssue(Engine engine,Api api,bool x64,bool nativeFg,bool bridge)
    {
        if(engine==Engine.OptiScaler)return Ui.Get("MoreEngines.HSFFlagsOptiScalerAsA");
        if(engine is Engine.Chicken or Engine.Turkey)return Ui.Get("MoreEngines.ThisEngineHasItsOwn");
        if(engine is Engine.Paid15 or Engine.Paid16)return Ui.Get("MoreEngines.PaidNRHasItsOwn");
        if(bridge)return Ui.Get("MoreEngines.TheOptionalDLSS5Bridge");
        if(api==Api.Unknown)return Ui.Get("MoreEngines.SelectTheGraphicsAPITo");
        if(api==Api.DX10)return Ui.Get("MoreEngines.HSFHasNoDX10Path");
        if(api==Api.DX12&&!x64)return Ui.Get("MoreEngines.UseA64BitGame");
        return "";
    }

    void InstallHsf(Ini rs,bool feeder)
    {
        var g=S.Game;
        bool flow=S.Api!=Api.DX12 || !S.NativeDlss;
        if(Directory.Exists(Path.Combine(g.Folder,"HSF_streamline","mods")))
            throw new IOException(Ui.Get("MoreEngines.AnHSFModsFolderIs"));
        const string src=Library.HsfDir;
        foreach(var key in lib.Hashes.Keys.Where(k=>k.StartsWith(src,StringComparison.Ordinal)))
        {
            var path=key[src.Length..];
            if(path=="HSF.ini" || path==(g.X64?"hsf.addon32":"hsf.addon64"))continue;
            string destination=path is "LICENSE.txt" or "README.txt" || path.StartsWith("licenses/")?"HSF_streamline/docs/"+path:path;
            FileFrom(key,destination);
        }
        const string provider="HSF/ANR/";
        var anr=lib.Hashes.Keys.Where(k=>k.StartsWith(provider,StringComparison.Ordinal)).ToArray();
        if(anr.Length>0&&anr.All(k=>File.Exists(Local.In(Local.Lib,k))))
        {
            foreach(var key in anr)FileFrom(key,"HSF_anr/"+key[provider.Length..]);
            Modules.Add(Ui.Get("MoreEngines.Anr"));
        }
        else Notes.Add(Ui.Get("MoreEngines.NoAnr"));
        var hs=new Ini(lib.Template(src+"HSF.ini"));
        hs.Set("HSF","Extra",1);
        hs.Set("HSF","FgEngine","dlssg");
        hs.Set("HSF","DlssgFrames",S.Factor-1);
        hs.Set("HSF","MfgUnlock",S.Mfg?1:0);
        hs.Set("HSF","Reflex2",0);
        Modules.Add(Ui.Get("MoreEngines.HSF0130DLSS",S.Factor));
        if(S.Mfg)Modules.Add(Ui.Get("MoreEngines.HSFBuiltInMFGExperimental"));
        if(S.Engine!=Engine.HsfOnly)
            Notes.Add(Ui.Get("MoreEngines.ExperimentalRenoDXHSFCombinationCheck"));
        if(S.Engine!=Engine.HsfOnly && S.Api==Api.DX9)
            Notes.Add(Ui.Get("MoreEngines.ForNRDgVoodooTranslatesDX9"));
        if(flow)
        {
            if(lib.Launchpad)
            {
                Tree("iMMERSE-main","reshade-shaders/");
                rs.Set("GENERAL","EffectSearchPaths",@".\reshade-shaders\Shaders");
                rs.Set("GENERAL","TextureSearchPaths",@".\reshade-shaders\Textures");
                if(!feeder)
                {
                    rs.Set("GENERAL","PresetPath",@".\NR-HSF.ini");
                    const string order="MartysMods_Launchpad@MartysMods_LAUNCHPAD.fx,HSF_Motion@HSF.fx";
                    Add(Asset.Text("NR-HSF.ini",$"Techniques={order}\nTechniqueSorting={order}\n"));
                }
                Modules.Add(Ui.Get("MoreEngines.IMMERSELaunchPadAutomaticFlow"));
            }
            else if(!feeder)
            {
                Tree("Lumenite/LumeniteFX-mainline","reshade-shaders/",p=>p.StartsWith("Shaders/")||p.StartsWith("Textures/"));
                rs.Set("GENERAL","PresetPath",@".\NR-HSF.ini");
                const string tech="Lumenite_Kernel@lumenite_Kernel.fx";
                Add(Asset.Text("NR-HSF.ini",$"Techniques={tech}\nTechniqueSorting={tech}\n"));
                Modules.Add(Ui.Get("MoreEngines.LumeniteFXKernelOpticalFlow"));
            }
            if(!lib.Launchpad)C("Lumenite/LumeniteFX-mainline/LICENSE.md","HSF_streamline/docs/LumeniteFX-LICENSE.md");
            hs.Set("HSF","Source",lib.Launchpad?"launchpad":"lumenite");
            Notes.Add(Ui.Get("MoreEngines.KeepGenericDepthAndThe"));
            if(S.Factor>=5)Notes.Insert(0,Ui.Get("MoreEngines.5And6WithOptical"));
        }
        if(S.Api==Api.OpenGL || (S.Api==Api.Vulkan && !g.X64))Notes.Add(Ui.Get("MoreEngines.ExperimentalHSFPathTestFrame"));
        if(S.FrameWarp)PrepareWarp();
        Add(Asset.Text("HSF.ini",hs.ToString()));
        Instructions=Ui.Get("MoreEngines.PressHomeOpenHSFAnd")+
            (S.Api==Api.DX12?Ui.Get("MoreEngines.RestartOnceIfPrompted")+(S.NativeDlss?Ui.Get("MoreEngines.EnableInGameDLSS"):""):Ui.Get("MoreEngines.UseWindowedOrBorderlessMode"))+
            (S.FrameWarp?Ui.Get("MoreEngines.AfterTheRestartEnableREFLEX"):"");
    }

    public const string WarpDll="nvngx_latewarp.dll";
    const string WarpSha="4CD075C1602458F731480DB39C8C84965FB15C36E77C5ECC3304A6C199A893D2";
    void PrepareWarp()
    {
        var g=S.Game;
        string source=g.WarpPath??S.WarpFile??(Testing.Scratch!=null?Path.Combine(Testing.Scratch,WarpDll):lib.WarpRuntime??Path.Combine(Local.Lib,WarpDll));
        if(!File.Exists(source))throw new IOException(Ui.Get("MoreEngines.ChooseYourOwnNVIDIANvngx"));
        if(!Path.GetFileName(source).Equals(WarpDll,StringComparison.OrdinalIgnoreCase)||new FileInfo(source).Length>100*1024*1024)
            throw new IOException(Ui.Get("MoreEngines.ChooseTheOriginalNVIDIANvngx"));
        var asset=Asset.Content("HSF_streamline/"+WarpDll,Ui.Get("MoreEngines.LocalNVIDIAFrameWarp310"),File.ReadAllBytes(source));
        if(asset.Hash!=WarpSha)throw new IOException(Ui.Get("MoreEngines.TheFrameWarpFileDoes"));
        if(g.WarpPath==null)
        {
            Add(asset);
            Notes.Add(Ui.Get("MoreEngines.HSFMayCopyTheNVIDIA"));
        }
        else Notes.Add(Ui.Get("MoreEngines.KeepingTheGameSExisting"));
        Modules.Add(Ui.Get("MoreEngines.Reflex2FrameWarpBeta"));
        Notes.Add(Ui.Get("MoreEngines.FrameWarpStaysOffUntil"));
    }

    static readonly string[] families="version winmm winhttp wininet dinput8 dsound xinput1_4 xinput1_3 xinput1_2 xinput1_1 xinput9_1_0 xinputuap binkw64 bink2w64 d3d9 d3d10 d3d11 d3d12 dxgi".Split(' ').Select(x=>x+".dll").ToArray();
    public static bool KeepExistingProxy(Settings s,string name)=>s.Engine==Engine.Turkey&&s.NativeFg&&s.Mfg&&s.Api==Api.DX12&&
        families.Contains(name,StringComparer.OrdinalIgnoreCase)&&!name.Equals("dxgi.dll",StringComparison.OrdinalIgnoreCase);
    internal static string? FreeProxy(IEnumerable<string> imports,string folder,IEnumerable<string> planned)=>
        families.FirstOrDefault(n=>imports.Contains(n,StringComparer.OrdinalIgnoreCase)&&!planned.Contains(n,StringComparer.OrdinalIgnoreCase)
            && !File.Exists(Path.Combine(folder,n))&&!Directory.Exists(Path.Combine(folder,n)));
    public static readonly string[] StageNames=[Ui.Get("MoreEngines.BeforeScaling"),Ui.Get("MoreEngines.AfterScaling"),Ui.Get("MoreEngines.BeforeFrameGen")];
    void Turkey()
    {
        if(S.Api is Api.DX10 or Api.OpenGL)
        {
            Errors.Add(Ui.Get("MoreEngines.TurkeySupportForThisAPI"));
            return;
        }
        const string src=Library.TurkeyDir;
        bool x64=S.Game.X64;
        string runtime=x64?"DLLs-SideDish/":"host64/";
        Modules.Add(Ui.Get("MoreEngines.StuffedTurkey070075"));
        Modules.Add(Ui.Get(S.Series==50?"Runtime.Nvidia":"Runtime.Community"));
        var rs=ReShade(S.Api==Api.DX9?Api.Vulkan:S.Api);
        string stage=new[]{"upstream","reconstructed","before_framegen"}[S.TurkeyStage];
        rs.Set("Turkey.NR","pass1.stage",stage);
        Modules.Add(Ui.Get("MoreEngines.PreferredPlacement")+StageNames[S.TurkeyStage]);
        Notes.Add(Ui.Get("MoreEngines.CheckTheFirstPassIn"));
        FileFrom(src+(x64?"stuffed-turkey.addon64":"stuffed-turkey.addon32"));
        FileFrom(src+runtime+"nvngx.dll",runtime+"nvngx.dll");
        if(!x64)
        {
            FileFrom(src+"host64/stuffed-turkey-host64.exe","host64/stuffed-turkey-host64.exe");
            Modules.Add(Ui.Get("MoreEngines.TurkeyX64Worker"));
        }
        foreach(var fx in new[]{"StuffedTurkey.fx","TurkeyMotion.fx"})
            FileFrom(src+"ReShade-Shaders/Shaders/"+fx,"reshade-shaders/Shaders/"+fx);
        FileFrom(Library.NR,runtime+Library.NR);
        FileFrom(Library.SDK+"nvngx_dlss.dll",runtime+"nvngx_dlss.dll");
        Modules.Add(Ui.Get("MoreEngines.PrivateSRTurkeyMotion"));
        if(S.Api==Api.DX9)
        {
            FileFrom(src+"TurkeyVK/"+(x64?"x64":"x86")+"/d3d9.dll","d3d9.dll");
            Modules.Add(Ui.Get("MoreEngines.TurkeyVKDX9Vulkan"));
        }
        if(S.InjectFg)
        {
            FileFrom(Library.SDK+"nvngx_dlssg.dll",runtime+"nvngx_dlssg.dll");
            Modules.Add(Ui.Get("MoreEngines.TurkeyFG")+S.Factor+Ui.Get("MoreEngines.Requested"));
            Notes.Add(Ui.Get("MoreEngines.Select")+S.Factor+Ui.Get("MoreEngines.InTurkeySMultiFrameGen"));
        }
        if(S.NativeFg && S.Mfg)
        {
            bool guess=S.Game.XboxPackage!=null&&x64&&S.Api==Api.DX12;
            string[] order=["version.dll","winmm.dll","xinput1_3.dll","xinput1_4.dll","winhttp.dll","wininet.dll","dinput8.dll","dsound.dll","xinput9_1_0.dll","xinput1_2.dll","xinput1_1.dll","xinputuap.dll"];
            var available=order.Where(n=>FreeProxy([n],S.Game.Folder,Files.Select(a=>a.Target))!=null).ToArray();
            string? proxy=guess?available.FirstOrDefault():x64 && S.Api==Api.DX12 && S.Game.XboxPackage==null?
                FreeProxy(Scanner.ReadPe(S.Game.Exe).imports,S.Game.Folder,Files.Select(a=>a.Target)):null;
            if(proxy==null)
                Errors.Add(S.Game.XboxPackage!=null?Ui.Get("MoreEngines.NoFreeXboxFallbackName"):Ui.Get("MoreEngines.TurkeyNeedsX64DX12And"));
            else
            {
                FileFrom(src+"stuffed-turkey-native-ngx-proxy.dll",proxy);
                Modules.Add((guess?Ui.Get("MoreEngines.UnverifiedXboxProxy"):Ui.Get("MoreEngines.NativeProxy"))+proxy);
                if(guess)
                {
                    Notes.Insert(0,Ui.Get("MoreEngines.XboxHidesImportsTheLow")+proxy+Ui.Get("MoreEngines.MayNeverLoadIfNative"));
                    Add(Asset.Text("NAME_AVAILABLE.txt",$"""
                    Stuffed Turkey • Game Pass native MFG
                    Game folder   {S.Game.Folder}
                    Original installed name   {proxy}
                    Xbox prevented import verification. The selected low-collision name may not load.
                    Launch through Xbox, enable native FG and check Turkey's native MFG panel and measured counters.
                    If the panel is missing, close the game completely. Rename ONLY the installed proxy above
                    to ONE other free name below. Try one at a time. Never overwrite another file or keep multiple copies.
                    These names were free during setup. Check again before renaming. Skip any occupied name.
                    Return the file to {proxy} before Check installation or Restore so Pilot can find it.
                    If no name works, restore this profile and use in-game FG.

                    {string.Join("\n",available)}
                    """));
                }
                Notes.Add("Existing DLLs are preserved. Check compatibility with any other installed loaders.");
                Modules.Add(Ui.Get("MoreEngines.TurkeyNativeDX12MFG")+S.Factor+Ui.Get("MoreEngines.Requested"));
                Notes.Add(Ui.Get("MoreEngines.EnableFGInGameChoose"));
            }
        }
        Add(Asset.Text("ReShade.ini",rs.ToString()));
        Notes.Insert(0,Ui.Get("MoreEngines.TurkeyStartsDisarmedEveryLaunch"));
        Instructions=Ui.Get("MoreEngines.PressHomeStuffedTurkeyAnd")+StageNames[S.TurkeyStage]+Ui.Get("MoreEngines.EnableTheStuffedTurkeyEffectFor")+
            (S.NativeFg?Ui.Get("MoreEngines.UseInGameFG"):"")+(S.UseGeneration?Ui.Get("MoreEngines.Request0InMultiFrameGen",S.Factor):"");
    }
}
