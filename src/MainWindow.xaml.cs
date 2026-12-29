using Microsoft.Win32;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Input;

namespace Dlss5Pilot;

public partial class MainWindow : Window
{
    readonly Compatibility db=new();
    readonly Library? nvidia;
    Library lib=>nvidia??throw new InvalidOperationException();
    readonly GpuDevice? radeon;
    bool IsRadeon=>radeon!=null;
    bool SupportedGpu=>IsRadeon?radeon!.Rdna is 3 or 4:series>0;
    Game? game;
    Plan? plan;
    Receipt? receipt;
    bool ready, busy,guard;
    string? hdr;
    readonly Brush orange=Ink("#FFC687"),red=Ink("#F6A49E");
    static SolidColorBrush Ink(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    Brush Accent=>(Brush)FindResource("Accent");
    Engine Current => IsRadeon?Engine.Amd:Paid15.IsChecked==true?Engine.Paid15:Paid16.IsChecked==true?Engine.Paid16: Sf.IsChecked==true?Engine.ShortFuse:Lc.IsChecked==true?Engine.Lecram:Dfc.IsChecked==true?Engine.Chicken:Turkey.IsChecked==true?Engine.Turkey:HsfOnly.IsChecked==true?Engine.HsfOnly:Engine.OptiScaler;
    static Visibility ShowIf(bool visible)=>visible?Visibility.Visible:Visibility.Collapsed;
    Api SelectedApi=>ApiBox.SelectedIndex<1?Api.Unknown:(Api)ApiBox.SelectedIndex;
    static readonly string[] Apis=[Ui.Get("MainWindow.Choose"),Ui.Get("MainWindow.DX9"),Ui.Get("MainWindow.DX10"),Ui.Get("MainWindow.DX11"),Ui.Get("MainWindow.DX12"),Ui.Get("MainWindow.Vulkan"),Ui.Get("MainWindow.OpenGL")];

    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(nint hwnd,int attr,ref int value,int size);
    internal static void Chrome(Window window)
    {
        window.SourceInitialized+=(_,_)=>{int yes=1;DwmSetWindowAttribute(new WindowInteropHelper(window).Handle,20,ref yes,4);};
    }
    public MainWindow():this(null){}
    internal MainWindow(GpuDevice? device)
    {
        radeon=device is {Amd:true}?device:null;
        InitializeComponent();Chrome(this);
        VersionText.Text=typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        PaidSetup.Visibility=ShowIf(!IsRadeon);
        if(!IsRadeon)
        {
            nvidia=new Library();
            Paid15Sub.Text=PaidSubtitle(Engine.Paid15);
            Paid16Sub.Text=PaidSubtitle(Engine.Paid16);
        }
        db.Load();
        ApiBox.ItemsSource=IsRadeon?Apis[..^1]:Apis;ApiBox.SelectedIndex=0;
        Preset.ItemsSource=new[]{Ui.Get("MainWindow.Performance"),Ui.Get("MainWindow.Balanced"),Ui.Get("MainWindow.Cinematic"),Ui.Get("MainWindow.Custom")};Preset.SelectedIndex=1;
        Passes.ItemsSource=new[]{Ui.Get("MainWindow.1Pass"),Ui.Get("MainWindow.2Passes"),Ui.Get("MainWindow.3Passes")};Passes.SelectedIndex=0;
        Factor.ItemsSource=new[]{"3×","4×"};Factor.SelectedIndex=0;
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        if(IsRadeon)InitRadeon();
        InitPerformance();
        ready=true;RenderPlan();
        double max=SystemParameters.WorkArea.Height-35;if(max>630)Height=Math.Min(max,Height);
        InitExtras();
    }
    internal static string Gpu()
    {
        try
        {
            string path=Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe");
            if(!File.Exists(path))path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvidia-smi.exe");
            if(!File.Exists(path))return Ui.Get("MainWindow.GPUUnavailable");
            using var proc=Process.Start(new ProcessStartInfo(path,"--query-gpu=name,driver_version --format=csv,noheader") {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true});
            if(proc!=null && proc.WaitForExit(4000) && proc.ExitCode==0)
                return proc.StandardOutput.ReadToEnd().Split('\n').Select(s=>s.Trim().Replace("NVIDIA GeForce ","").Replace(", ",Ui.Get("MainWindow.Driver"))).FirstOrDefault(s=>Series(s)>0)??Ui.Get("MainWindow.UnsupportedGPU");
        }
        catch{}
        return Ui.Get("MainWindow.GPUUnavailable");
    }
    internal async Task RepairRuntimes()
    {
        if(IsRadeon||!SupportedGpu||!RuntimePack.External)return;
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(15));
        void Stop(object? sender,EventArgs args)=>stop.Cancel();
        Closed+=Stop;
        try
        {
            var missing=RuntimePack.Missing(Local.Lib,series);
            if(missing.Length==0)return;
            Tell(Ui.Get("Runtime.Recovering"));
            await Task.Run(()=>RuntimePack.Recover(Local.Lib,missing,Local.Root,stop.Token));
            if(!IsVisible)return;
            if(missing.Contains(RuntimePack.Official))lib.OfficialReady();
            RenderPlan();
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            if(IsVisible)Dialog(Ui.Get("Runtime.RepairTitle"),Ui.Get("Runtime.RepairHelp",RuntimePack.ArchiveName));
        }
        finally{Closed-=Stop;}
    }
    internal async Task PrepareEngines()
    {
        if(Testing.Scratch!=null||!SupportedGpu)return;
        using var stop=new CancellationTokenSource();
        void Stop(object? sender,EventArgs args)=>stop.Cancel();
        Closed+=Stop;
        try
        {
            var progress=new Progress<string>(name=>Tell(Ui.Get("Runtime.EngineProgress",name)));
            var failed=await Task.Run(()=>EngineSetup.Prepare(Local.Lib,IsRadeon,progress,stop.Token));
            if(!IsVisible)return;
            if(!IsRadeon){lib.RefreshShaders();if(!lib.Dfc7&&File.Exists(Local.In(Local.Lib,"DFC/payload/dfc-payload.json")))lib.DiscoverChicken();}
            RenderPlan();
            if(failed.Length>0)Tell(Ui.Get("Runtime.EngineFailed",string.Join(", ",failed)));
            else if(Status.Text!=Ui.Get("Interface.ReadyOfflineSinglePlayerGames"))Tell(Ui.Get("Runtime.EngineDone"));
        }
        catch(OperationCanceledException){}
        catch(Exception ex) when(ex is not OutOfMemoryException){if(IsVisible)Tell(Ui.Get("Runtime.EngineFailed",ex.Message));}
        finally{Closed-=Stop;}
    }
    internal async Task PrepareCommunity()
    {
        if(IsRadeon||lib.HasCommunity||Testing.Scratch!=null)return;
        using var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(10));
        void Stop(object? sender,EventArgs args)=>cancel.Cancel();
        Closed+=Stop;
        Tell(Ui.Get("Runtime.Fetching"));
        try
        {
            await Task.Run(()=>RuntimePack.DownloadCommunity(Local.Lib,cancel.Token));
            if(!IsVisible)return;
            lib.CommunityReady();
            RenderPlan();
            Tell(Ui.Get("Runtime.Downloaded"));
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException)
        {
            if(IsVisible)Tell(Ui.Get("Runtime.DownloadFailed"));
        }
        finally{Closed-=Stop;}
    }
    void Tell(string message){Status.Text=message;Status.ToolTip=message;}
    void Working(bool state,string info)
    {
        busy=state; Editor.IsEnabled=!busy&&(IsRadeon||SupportedGpu);
        AllowDrop=!busy; Mouse.OverrideCursor=busy?Cursors.Wait:null;Tell(info);
    }
    void Error(Exception e)
    {
        string reason=string.IsNullOrWhiteSpace(e.Message)?Program.Report(e,"Action"):e.Message;
        Working(false,Ui.Get("MainWindow.ActionStopped")+reason);
        Dialog(Ui.Get("MainWindow.ActionStopped2"),reason);
    }
    void OnDrag(object sender,DragEventArgs e)
    {
        e.Effects=!busy && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
    }
    async void OnDrop(object sender,DragEventArgs e)
    {
        if(e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length==1 && !busy)
        {
            if(!IsRadeon&&(EngineSetup.IsLocalArchive(paths[0])||paths[0].EndsWith(".zip",StringComparison.OrdinalIgnoreCase)))await ImportFile(paths[0]);
            else await Pick(paths[0]);
        }
    }
    async void BrowseXbox(object sender,RoutedEventArgs e)
    {
        var dlg=new OpenFolderDialog{Title=Ui.Get("MainWindow.SelectTheXboxGameFolder")};
        if(dlg.ShowDialog(this)==true)await Pick(dlg.FolderName);
    }
    async void BrowseGame(object sender,RoutedEventArgs e)
    {
        var dlg=new OpenFileDialog{Filter=Ui.Get("MainWindow.GameFileType").Replace("|","")+"|*.exe",Title=Ui.Get("MainWindow.ChooseTheGameSRendering")};
        if(dlg.ShowDialog(this)==true)await Pick(dlg.FileName);
    }
    public async Task Pick(string path)
    {
        if(busy)return;
        Working(true,IsRadeon?A("Scanning"):Ui.Get("MainWindow.CheckingTheExecutableAndMatching"));
        try
        {
            var selected=await Task.Run(()=>Scanner.Analyze(path,db,IsRadeon));
            ShowGame(selected);
            Working(false,game!.Block!=""?Ui.Get("MainWindow.ProtectedOrUnsupportedGame"):receipt!=null?Ui.Get("MainWindow.ManagedInstallationSelected"):Ui.Get("MainWindow.ScannedLocally")+game.Source+Ui.Get("MainWindow.VerifyDetectedSettings"));
        }
        catch(Exception ex){Error(ex);}
    }
    internal void ShowGame(Game g)
    {
        game=g;guard=true;forcedHsf=false;Stage.Value=2;
        try
        {
            receipt=Install.Read(g.Exe);
            GameName.Text=g.Name;ExePath.Text=g.Exe;ExePath.ToolTip=g.Exe;
            Bitness.Text=g.XboxPackage!=null?Ui.Get("MainWindow.WinGDKX64"):g.X64?Ui.Get("MainWindow.64Bit"):Ui.Get("MainWindow.32Bit");
            if(IsRadeon)SelectRadeonGame(g);
            else SelectGeForceGame(g);
        }
        finally{guard=false;}
        RenderPlan();
    }
    void SelectGeForceGame(Game g)
    {
        ApiBox.SelectedIndex=(int)g.Api;
        NativeFg.IsChecked=g.Fg;Dlss.IsChecked=g.Dlss;
        FG.IsChecked=false;MFG.IsChecked=false;Hdr.IsChecked=false;UseBridge.IsChecked=false;hdr=null;
        Hsf.IsChecked=false;FrameWarp.IsChecked=false;
        if(receipt!=null&&OwnProfile(receipt))
        {
            if(Enum.TryParse<Api>(receipt.Api,out var a))ApiBox.SelectedIndex=(int)a;
            (receipt.Engine switch{"RenoDX · ShortFuse"=>Sf,"RenoDX · Lecram"=>Lc,"Deep Fried Chicken"=>Dfc,"Stuffed Turkey"=>Turkey,string paid15 when paid15.StartsWith("Lecram 15.")=>Paid15,string b when b.StartsWith("Lecram 16.")=>Paid16,"HSF only"=>HsfOnly,_=>F5}).IsChecked=true;
            if(receipt.Choice is {} s)
            {
                NativeFg.IsChecked=s.NativeFg;Dlss.IsChecked=s.NativeDlss;
                FG.IsChecked=s.AddFg;MFG.IsChecked=s.Mfg;Hdr.IsChecked=s.Hdr;UseBridge.IsChecked=s.Bridge;
                Hsf.IsChecked=s.UseHsf;FrameWarp.IsChecked=s.FrameWarp;
                SetFactors(s.UseHsf);Factor.SelectedIndex=s.Multiplier-(s.UseHsf?2:3);Stage.Value=s.TurkeyStage;
                Strength.Value=s.Strength;Scale.Value=s.Scale;Passes.SelectedIndex=s.Passes-1;PreSr.IsChecked=s.Before;
                Preset.SelectedIndex=(s.Strength,s.Scale,s.Passes,s.Before) switch{(35,50,1,true)=>0,(60,75,1,true)=>1,(85,100,2,false)=>2,_=>3};
            }
        }
    }
    void OnPreset(object sender,SelectionChangedEventArgs e)
    {
        if(!ready||guard||Preset.SelectedIndex==3)return;
        if(IsRadeon){SetRadeonPreset();return;}
        guard=true;
        (Strength.Value,Scale.Value,Passes.SelectedIndex,PreSr.IsChecked)=Preset.SelectedIndex switch
        {
            0=>(35d,50d,0,true),2=>(85d,100d,1,false),_=>(60d,75d,0,true)
        };
        guard=false;RenderPlan();
    }
    void OnTune(object sender,RoutedEventArgs e)
    {
        if(!ready||guard)return;
        guard=true;Preset.SelectedIndex=3;guard=false;RenderPlan();
    }
    void NativeChange(object sender,RoutedEventArgs e)
    {
        if(NativeFg.IsChecked==true)FG.IsChecked=false;
        Changed(sender,e);
    }
    void Changed(object sender,RoutedEventArgs e)
    {
        if(!ready||guard)return;
        try { ApplySelection(sender); }
        catch(Exception error) when(Testing.Scratch==null && error is not OutOfMemoryException)
        {
            guard=false;
            plan=null;
            Submit.IsEnabled=ViewFiles.IsEnabled=false;
            ExportFiles.Visibility=Visibility.Collapsed;
            Packages.Children.Clear();
            Warning.Text=Ui.Get("MainWindow.PreviewFailed");
            Tell(Warning.Text);
            Dialog(Warning.Text,Program.Report(error,SelectionContext));
        }
    }
    internal string SelectionContext=>$"Engine={Current}, API={SelectedApi}, game selected={game!=null}, HSF={Hsf.IsChecked}";
    void ApplySelection(object sender)
    {
        if(IsRadeon){RenderPlan();return;}
        if(sender==ApiBox && game?.ReportApis.Length>0&&!game.ReportApis.Contains(SelectedApi)){guard=true;ApiBox.SelectedIndex=(int)game.ReportApis[0];guard=false;}
        if(sender==ApiBox)
        {
            FG.IsChecked=MFG.IsChecked=FrameWarp.IsChecked=UseBridge.IsChecked=false;
        }
        if(sender is RadioButton)
        {
            if(Current is Engine.Paid15 or Engine.Paid16 || paidSelected)
                FG.IsChecked=MFG.IsChecked=false;
            Hdr.IsChecked=false;hdr=null;UseBridge.IsChecked=false;
            Hsf.IsChecked=false;FrameWarp.IsChecked=false;
        }
        if(Current is Engine.Paid15 or Engine.Paid16)
        {
            if(sender==FG&&FG.IsChecked==true)MFG.IsChecked=false;
            if(sender==MFG&&MFG.IsChecked==true)FG.IsChecked=false;
        }
        RenderPlan();
    }
    bool hsfFactors,extendedFactors,paidSelected;
    int Multiplier=>Factor.SelectedIndex+(hsfFactors?2:3);
    void SetFactors(bool hsf)
    {
        bool extended=Current is Engine.Paid15 or Engine.Paid16;
        if(hsfFactors==hsf&&extendedFactors==extended)return;
        var prior=guard;guard=true;
        int previous=Multiplier;
        hsfFactors=hsf;
        extendedFactors=extended;
        Factor.ItemsSource=hsf?new[]{"2×","3×","4×","5×","6×"}:extended?new[]{"3×","4×","5×","6×"}:new[]{"3×","4×"};
        Factor.SelectedIndex=Math.Clamp(previous,3,extended?6:4)-(hsf?2:3);
        guard=prior;
    }
    bool forcedHsf;
    void UpdateGeneration(bool native)
    {
        bool only=Current==Engine.HsfOnly,paid=Current is Engine.Paid15 or Engine.Paid16;
        bool gl=SelectedApi==Api.OpenGL;
        bool x64=game?.X64==true;
        var issue=Plan.HsfIssue(Current,SelectedApi,game==null||x64,native,UseBridge.IsChecked==true);
        HsfOptions.Visibility=ShowIf(Current is Engine.ShortFuse or Engine.Lecram);
        Hsf.IsEnabled=issue=="";
        if(issue!=""||only)Hsf.IsChecked=false;
        bool hsf=only||Hsf.IsChecked==true;
        bool force=hsf&&issue=="";
        if(force||forcedHsf)
        {
            FG.IsChecked=force&&gl;
            MFG.IsChecked=force&&!gl;
        }
        forcedHsf=force;
        paidSelected=paid;
        bool canPaid=!native&&x64&&SelectedApi==Api.DX12&&series>=40;
        bool turkeyBlocked=Current==Engine.Turkey&&native&&SelectedApi!=Api.DX12;
        bool genericBlocked=!hsf&&!paid&&Current!=Engine.Chicken&&Current!=Engine.Turkey&&
            (SelectedApi==Api.DX10||(!x64&&SelectedApi is Api.Vulkan or Api.DX12));
        FG.IsEnabled=paid?canPaid:!hsf&&!native&&!gl&&!genericBlocked;
        bool paidUnlock=paid&&series==40&&x64&&UnlockChoice.Supports(SelectedApi);
        MFG.IsEnabled=!hsf&&!gl&&!genericBlocked&&!turkeyBlocked&&(!paid||paidUnlock||canPaid&&series==50);
        UnlockStatus.Visibility=ShowIf(paidUnlock);
        if(paidUnlock)
        {
            var choice=UnlockChoice.For(game!,SelectedApi);
            UnlockStatus.Text=choice.Status;
            UnlockStatus.Foreground=choice.Reported?Accent:orange;
        }
        if(!FG.IsEnabled&&!force)FG.IsChecked=false;
        if(!MFG.IsEnabled&&!force)MFG.IsChecked=false;
        FgLabel.Text=Ui.Get(paid?"Generation.FG":"Interface.AddFG");
        MultiLabel.Text=Ui.Get(paid?"Generation.Multi":"Interface.MultiFrame");
        FgText.Text=hsf?Ui.Get("MainWindow.HandledByHSF"):native?Ui.Get("MainWindow.AlreadyInGame"):Ui.Get("Interface.ForGamesWithoutFG");
        HsfInfo.Text=issue!=""?issue:force?(native?Ui.Get("MainWindow.ReplacesNativeFGTurnOff"):Ui.Get("MainWindow.HSFProvidesGenerationWithoutAnother")):Ui.Get("MainWindow.UseHSFForGenerationAnd");
        Hsf.ToolTip=HsfInfo.Text;
        SetFactors(hsf);
        if(hsf&&Multiplier==2&&series==40)Factor.SelectedIndex=1;
        bool manual=paidUnlock&&UnlockChoice.For(game!,SelectedApi).Dash&&(native||SelectedApi!=Api.DX12);
        Factor.Visibility=ShowIf(!paid||!manual&&MFG.IsEnabled);
        Factor.IsEnabled=!manual&&MFG.IsChecked==true;
        DisableItems(Factor,i=>!(hsf&&i==0&&series==40));
        bool v16=Current==Engine.Paid16;
        bool show=x64&&force&&SelectedApi==Api.DX12;
        WarpOptions.Visibility=ShowIf(show||v16);
        LecramWarp.Visibility=ShowIf(v16);
        FrameWarp.Visibility=ShowIf(!v16);
        FrameWarp.IsEnabled=show&&!v16&&Dlss.IsChecked==true&&game?.ReLimiter==false;
        if(!FrameWarp.IsEnabled)FrameWarp.IsChecked=false;
        WarpHint.Text=v16?Ui.Get("MainWindow.CheckFrameWarpInNR"):game?.ReLimiter==true?Ui.Get("MainWindow.ReLimiterIsIncompatibleWithHSF"):!FrameWarp.IsEnabled?
            Ui.Get("MainWindow.RequiresNativeDLSSUpscaling"):Ui.Get("MainWindow.OffByDefaultRestartOnce");
        FgHint.Text=force?(gl?Ui.Get("MainWindow.HSF2Only"):Ui.Get("MainWindow.HSFMultiplierLockedOn")):native?Ui.Get("MainWindow.GameProvidesFG"):hsf?Ui.Get("MainWindow.HSF"):Ui.Get("MainWindow.Optional");
        if(paid)
        {
            FgHint.Text=Ui.Get(native?"MainWindow.GameProvidesFG":paidUnlock?"Unlock.Provider":"Generation.BuiltIn");
            if(paidUnlock)MultiLabel.Text=Ui.Get(manual?"Unlock.Manual":"Unlock.Multiplier");
            FgText.Text=Ui.Get(native?"MainWindow.AlreadyInGame":"Generation.Single");
            GenerationTip.Text=Ui.Get(v16?"Generation.V16":"Generation.V15")+" "+
                Ui.Get(game==null?"Generation.Select":native?"Generation.Native":!x64||SelectedApi!=Api.DX12?"Generation.Api":
                    series<40?"Generation.Gpu":"Generation.Enable");
            if(paidUnlock)
                GenerationTip.Text=Ui.Get(native?"Unlock.Native":SelectedApi==Api.DX12?"Unlock.Nr":"Unlock.External");
            if(native&&game?.RelatedReport==true&&NativeFg.IsChecked!=true)
                GenerationTip.Text=Ui.Get("Generation.Related")+" "+GenerationTip.Text;
            return;
        }
        GenerationTip.Text=only&&issue!=""?issue:gl?Ui.Get("MainWindow.OpenGLUsesExperimentalHSF2"):force?
            (native?Ui.Get("MainWindow.DisableInGameFG"):"")+(Multiplier>=5?Ui.Get("MainWindow.5And6CanReduce"):"")+Ui.Get("MainWindow.CheckFRAMEGENInHSF"):
            genericBlocked?Ui.Get("MainWindow.NoAddedFGOnThis"):
            MFG.IsChecked==true?(native?Ui.Get("MainWindow.EnableNativeFGInGame"):Ui.Get("MainWindow.MFGIncludesTheMissingFG")):native?
            Ui.Get("MainWindow.UseTheGameSettingsTo"):FG.IsChecked==true?Ui.Get("MainWindow.AddsA2FrameGeneration"):Ui.Get("MainWindow.LeaveBothOffToInstall");
    }
    void RenderPlan()
    {
        RenderSelection();
        if(ready)RenderPerformance();
    }
    void RenderSelection()
    {
        plan=null;
        if(!ready)return;
        if(receipt!=null&&!OwnProfile(receipt))
        {
            Choices.IsEnabled=ApiBox.IsEnabled=ViewFiles.IsEnabled=Submit.IsEnabled=false;
            ExportFiles.Visibility=NameGuide.Visibility=Launch.Visibility=ReportButton.Visibility=SearchApi.Visibility=Visibility.Collapsed;
            Restore.Visibility=Visibility.Visible;
            Packages.Children.Clear();Estimate.Text=Note.Text=Issue.Text="";
            Verdict.Text=Ui.Get("MainWindow.ManagedInstallationSelected");
            Warning.Text=A("Managed");
            PackageTitle.Text=Ui.Get("MainWindow.Installation");
            HelpCard.Visibility=PerformanceCard.Visibility=Visibility.Collapsed;
            return;
        }
        HelpCard.Visibility=PerformanceCard.Visibility=Visibility.Visible;
        if(IsRadeon){Choices.IsEnabled=true;RenderRadeon();return;}
        RefreshExtras();
        bool managed=receipt!=null, opt=Current==Engine.OptiScaler,dfc=Current==Engine.Chicken;
        Choices.IsEnabled=!managed&&series>0;
        if(series==0&&game!=null&&receipt==null){Submit.IsEnabled=false;ExportFiles.Visibility=Visibility.Collapsed;Warning.Text=Ui.Get("MainWindow.OnlyNVIDIAGeForceRTX20");return;}
        bool old=SelectedApi is Api.DX9 or Api.DX10 or Api.OpenGL || game?.X64==false;
        if(old){NativeFg.IsChecked=false;Dlss.IsChecked=false;}
        if(SelectedApi!=Api.DX12||game?.X64==false){Hdr.IsChecked=false;hdr=null;}
        bool native=NativeFg.IsChecked==true||((Current is Engine.Paid15 or Engine.Paid16)&&game?.OffersFg(SelectedApi)==true);
        ApiBox.IsEnabled=!managed&&series>0;
        NativeBox.IsEnabled=game!=null&&!managed&&!old;
        OptiSettings.Visibility=ShowIf(opt);AddonSettings.Visibility=ShowIf(!opt);
        CompareShortFuse.Visibility=ShowIf(Current==Engine.ShortFuse&&LoadShortFusePreview());
        bool needArchive=!managed&&(dfc&&!lib.Dfc7&&lib.ChickenFiles.Length==0||Current==Engine.Turkey&&!File.Exists(Path.Combine(Local.Lib,Library.TurkeyDir,"stuffed-turkey.addon64")));
        ImportLink.Visibility=ShowIf(!managed&&(dfc||Current==Engine.Turkey));
        ImportLink.ToolTip=Ui.Get(dfc?"Interface.DfcPlacement":"Interface.TurkeyPlacement");
        ImportDfc.Visibility=ShowIf(needArchive);
        Hdr.Visibility=ShowIf((Current is Engine.ShortFuse or Engine.Lecram or Engine.Paid15 or Engine.Paid16)&&SelectedApi==Api.DX12&&game?.X64==true);
        UseBridge.Visibility=ShowIf(Current==Engine.Lecram&&game?.X64==true&&Dlss.IsChecked==true&&SelectedApi is Api.DX11 or Api.Vulkan);
        if(UseBridge.Visibility!=Visibility.Visible)UseBridge.IsChecked=false;
        ReportButton.Visibility=ShowIf(game?.Reports.Length>0);
        DfcSub.Text=lib.Dfc7?Ui.Get("Engines.ChickenInstalledSubtitle"):lib.ChickenFiles.Length==0?Ui.Get("Engines.ChickenSubtitle"):Ui.Get("Engines.ChickenImportedSubtitle");
        StrengthText.Text=Ui.Get("MainWindow.Percentage",$"{Strength.Value:0}");ScaleText.Text=Ui.Get("MainWindow.Percentage",$"{Scale.Value:0}");
        AddonTip.Text=Current switch{
            Engine.Paid15=>Ui.Get("MainWindow.StablePaidNRWithIts"),
            Engine.Paid16=>Ui.Get("MainWindow.AlphaWithTheLookEditor"),
            Engine.ShortFuse=>Ui.Get("MainWindow.HomeRenoDXDLSSAdvancedA"),
            Engine.Lecram=>Ui.Get("MainWindow.YourLecramDLSS5OnlyBuild"),
            Engine.Turkey=>Ui.Get("MainWindow.HomeStuffedTurkeyNeuralRendering"),
            Engine.HsfOnly=>Ui.Get("MainWindow.FrameGenerationAndDX12Reflex"),
            Engine.Chicken when lib.Dfc7=>Ui.Get("MainWindow.UseHomeForChickenS"),
            _=>lib.ChickenFiles.Length>0?Ui.Get("MainWindow.PackageReadyUseHomeFor"):Ui.Get("MainWindow.SelectTheAuthorSDeep")};
        UpdateGeneration(native);
        Explain();
        CacheInfo.Text=db.Count==0?Ui.Get("MainWindow.LocalLookupUnavailable"):Ui.Get("MainWindow.CompatibilityData0Reports",$"{db.Count:N0}");
        Packages.Children.Clear();Warning.Foreground=orange;
        PackageTitle.Text=managed?Ui.Get("MainWindow.Installation"):Ui.Get("Interface.InstallPreview");
        Launch.Visibility=ShowIf(receipt is {Vulkan:true,Complete:true});
        Restore.Visibility=ShowIf(managed);
        ViewFiles.IsEnabled=game!=null;
        ExportFiles.Visibility=Visibility.Collapsed;
        Submit.Content=managed?Ui.Get("MainWindow.CheckInstallation"):Ui.Get("Interface.ReviewInstallation");
        Submit.IsEnabled=false;
        if(game==null)
        {
            Verdict.Text=Ui.Get("MainWindow.WaitingForAGame");Verdict.Foreground=Accent;
            Note.Text=Ui.Get(SelectedApi==Api.Unknown?"Routes.Browse":"Routes.Filtered");
            Row(opt?Ui.Get("MainWindow.OptiScalerF5"):Ui.Get("MainWindow.ReShade680"),true);
            Row(Current==Engine.HsfOnly?Ui.Get("MainWindow.HSFFrameGeneration013"):Ui.Get("MainWindow.DLSSNeuralRendering3109"),true);
            Row(Ui.Get("MainWindow.GameSpecificDependencies"),true);
            Estimate.Text=Ui.Get("MainWindow.SelectAGameToSee");
            Warning.Text=Current==Engine.HsfOnly?Ui.Get("MainWindow.HSFPreviewOfflineSinglePlayer"):dfc&&!lib.Dfc7&&lib.ChickenFiles.Length==0?Ui.Get("MainWindow.ChickenRequiresTheOriginalZIP"):Ui.Get(series==50?"Runtime.Nvidia":"Runtime.Community");
            return;
        }
        var report=game.Reports.FirstOrDefault(x=>x.Api==SelectedApi)??game.Reports.FirstOrDefault();
        Verdict.Text=game.Block!=""?Ui.Get("MainWindow.Blocked")+game.Block:
            report==null?Ui.Get("MainWindow.NoMatchingReport"):Ui.Get("MainWindow.Community01",report.Verdict,report.Api);
        Verdict.Foreground=game.Block!=""?red:report?.Verdict=="Works"?Accent:orange;
        Note.Text=report==null?Ui.Get("MainWindow.UseTheDetectedSettingsAs"):
            string.Join("  ·  ",new[]{report.Engine,report.Note}.Where(x=>!string.IsNullOrEmpty(x)));
        Note.ToolTip=report==null?Ui.Get("MainWindow.NoReportForThisFile"):report.Name+"  "+report.Build+"\n"+report.Known+Ui.Get("MainWindow.CommunityReportsMayUseDifferent");
        if(game.ReportApis.Length==0&&game.Block=="")
            Note.Text=Ui.Get("MainWindow.NoReportedGraphicsAPI")+(game.Api==Api.Unknown?Ui.Get("MainWindow.ChooseTheAPIUsedBy"):Ui.Get("MainWindow.VerifyTheLocalEstimate"))+Ui.Get("MainWindow.CheckTheGraphicsMenuLaunch");
        if(game.RelatedReport&&game.Block=="")
        {
            Verdict.Text=Ui.Get("MainWindow.XboxWinGDKNoExactReport");
            Verdict.Foreground=orange;
            Note.Text=Ui.Get("MainWindow.RelatedWin64ReportOnlyConfirm");
        }
        if(receipt is {} r)
        {
            foreach(string s in r.Modules)Row(s);
            Estimate.Text=Ui.Get("MainWindow.0ManagedFiles1",r.Entries.Count,r.Api);
            Warning.Text=r.Complete?r.Instructions:Ui.Get("MainWindow.InterruptedInstallUseRestoreTo");
            Submit.IsEnabled=true;return;
        }
        plan=Plan.Build(new(game,Current,SelectedApi,Dlss.IsChecked==true,native,FG.IsChecked==true,MFG.IsChecked==true,Multiplier,(int)Strength.Value,(int)Scale.Value,Passes.SelectedIndex+1,PreSr.IsChecked==true,Hdr.IsChecked==true,hdr,UseBridge.IsChecked==true,Hsf.IsChecked==true,FrameWarp.IsChecked==true,null,series,(int)Stage.Value),lib);
        if(Issue.Text.Length>0)plan.Notes.Insert(0,Issue.Text);
        NameGuide.Visibility=ShowIf(plan.Files.Any(a=>a.Target=="NAME_AVAILABLE.txt"));
        foreach(string s in plan.Modules)Row(s);
        if(plan.Errors.Count>0)Warning.Foreground=red;
        Warning.Text=plan.Errors.FirstOrDefault()??plan.Notes.FirstOrDefault()??(Current==Engine.HsfOnly?Ui.Get("MainWindow.HSFPreviewOfflineSinglePlayer"):Ui.Get(series==50?"Runtime.Nvidia":"Runtime.Community"));
        Estimate.Text=plan.Files.Count>0?Ui.Get("MainWindow.0Files1MB",plan.Files.Count,$"{plan.Files.Sum(a=>a.Size)/1048576d:N1}"):Ui.Get("MainWindow.NoFilesSelected");
        Submit.IsEnabled=plan.CanInstall;
        ExportFiles.Visibility=ShowIf(plan.CanExport);
    }
    void Row(string text,bool dim=false)
    {
        var line=new DockPanel{Margin=new Thickness(0,3,0,3)};
        line.Children.Add(new TextBlock{Text=dim?"○":"●",FontSize=11,Foreground=dim?Ink("#788DA5"):Accent,Width=19});
        line.Children.Add(new TextBlock{Text=text,Foreground=dim?Ink("#ABBED0"):Ink("#DFE8F2"),TextWrapping=TextWrapping.Wrap,FontSize=13});
        Packages.Children.Add(line);
    }
    bool LoadShortFusePreview()
    {
        if(ShortFuseThumbnail.Source!=null)return true;
        try
        {
            using var file=File.OpenRead(Local.In(Local.Data,"shortfuse-presets.png"));
            var picture=System.Windows.Media.Imaging.BitmapFrame.Create(file,
                System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            picture.Freeze();
            ShortFuseThumbnail.Source=picture;
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
        {
            // Optional artwork must never prevent profile setup.
            return false;
        }
    }
    void ShowShortFuseComparison(object sender,RoutedEventArgs e)
    {
        var view=new ContentControl{Content=ShortFuseThumbnail.Source,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,
            ContentTemplate=(DataTemplate)FindResource("ShortFuseComparison")};
        Dialog(Ui.Get("EngineGuide.ShortFuseTitle"),"",content:view);
    }
    internal static string DiscordPost(Engine engine)=>engine switch
    {
        Engine.Chicken=>"https://discord.com/channels/1543931653976498207/1543936250657120366/1569410856607817810",
        Engine.Turkey=>"https://discord.com/channels/1543931653976498207/1543936250657120366/1576527513423708261",
        _=>""
    };
    void OpenDfcDiscord(object sender,RoutedEventArgs e)
    {
        var post=DiscordPost(Current);
        if(busy||post=="")return;
        try{Process.Start(new ProcessStartInfo(post){UseShellExecute=true});}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException){Tell(post);}
    }
    async void ImportChicken(object sender,RoutedEventArgs e)
    {
        var d=new OpenFileDialog{Filter=Ui.Get("MainWindow.ChickenFileType").Replace("|","")+(Current==Engine.Turkey?"|"+EngineSetup.TurkeyFile:"|"+EngineSetup.ChickenFile+";*.zip;deep-fried-chicken.addon64"),InitialDirectory=Local.Lib};
        if(d.ShowDialog(this)==true)await ImportFile(d.FileName);
    }
    async Task ImportFile(string path)
    {
        try
        {
            if(EngineSetup.IsLocalArchive(path))
            {
                Working(true,Ui.Get("Runtime.EngineProgress",Path.GetFileName(path)));
                try{await Task.Run(()=>EngineSetup.ImportLocal(path,Local.Lib,default));}
                finally{Working(false,Ui.Get("Interface.ReadyOfflineSinglePlayerGames"));}
                if(Path.GetFileName(path).Equals(EngineSetup.ChickenFile,StringComparison.OrdinalIgnoreCase))lib.DiscoverChicken();
                RenderPlan();Tell(Ui.Get("Runtime.EngineDone"));return;
            }
            lib.ImportChicken(path);if(receipt==null)Dfc.IsChecked=true;
            RenderPlan();Tell(Ui.Get("MainWindow.LoadedChickenFrom")+path+Ui.Get("MainWindow.FilesWillBeCopiedOnly"));
        }
        catch(Exception e){Error(e);}
    }
    void ChooseHdr(object sender,RoutedEventArgs e)
    {
        var d=new OpenFileDialog{Filter=Ui.Get("MainWindow.HdrFileType").Replace("|","")+"|renodx*.addon64",InitialDirectory=Local.Lib};
        hdr=Hdr.IsChecked==true&&d.ShowDialog(this)==true?d.FileName:null;
        Hdr.IsChecked=hdr!=null;RenderPlan();
    }
    async void RefreshDb(object sender,RoutedEventArgs e)
    {
        if(IsRadeon)return;
        Working(true,Ui.Get("MainWindow.RefreshingThePublicCompatibilityList"));
        try
        {
            await db.Refresh();
            if(game!=null)
            {
                game=await Task.Run(()=>Scanner.Analyze(game.Exe,db));
                if(receipt==null&&game.ReportApis.Length>0&&!game.ReportApis.Contains(SelectedApi))
                    ApiBox.SelectedIndex=(int)game.Api;
            }
            RenderPlan();Working(false,Ui.Get("MainWindow.RefreshedFromDlss5CompatPages"));
        }
        catch(Exception ex){Working(false,Ui.Get("MainWindow.RefreshUnavailableKeptLocalReports")+ex.Message);}
    }
    async void FilesClick(object sender,RoutedEventArgs e)
    {
        if(IsRadeon&&receipt==null&&!await PrepareRadeon())return;
        if(receipt!=null)Dialog(Ui.Get("MainWindow.ManagedFiles"),receipt.Exe+"\n\n"+receipt.Instructions+"\n\n"+string.Join("\n",receipt.Entries.Select(x=>x.File+"   ←   "+x.Source)));
        else if(plan!=null)Dialog(Ui.Get("MainWindow.PackageContents"),plan.S.Game.Exe+"\n\n"+plan.Detail+Ui.Get("MainWindow.SourceHashesSHA256")+string.Join("\n",plan.Files.Select(x=>x.Target+"  "+x.Hash)));
    }
    async void ExportClick(object sender,RoutedEventArgs e)
    {
        if(busy || plan is not {CanInstall:true} p)return;
        if(!Dialog(Ui.Get("MainWindow.ExportALocalPackage"),p.S.Game.Exe+Ui.Get("MainWindow.ThisCreatesAPrivateCopy")+p.Detail,Ui.Get("MainWindow.ExportFiles")))return;
        Working(true,Ui.Get("MainWindow.CreatingALocalPackage"));
        try
        {
            var progress=new Progress<string>(Tell);
            string path=await Task.Run(()=>Install.Export(p,progress));
            Working(false,Ui.Get("MainWindow.ExportedTo")+path);
            if(Dialog(Ui.Get("MainWindow.PackageExported"),path+Ui.Get("MainWindow.TheFilesFolderContainsThe"),Ui.Get("MainWindow.OpenFolder")))
                Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        }
        catch(Exception ex){Error(ex);}
    }
    internal static string ReportUrl(Report r)=>"https://dlss5-compat.pages.dev/?q="+Uri.EscapeDataString(r.Name)+(r.Slug==""?"":"&game="+Uri.EscapeDataString(r.Slug));
    void ReportClick(object sender,RoutedEventArgs e)
    {
        if(game==null)return;
        if(IsRadeon)return;
        string details=string.Join("\n\n",game.Reports.Select(r=>Ui.Get("MainWindow.ReportDetails",r.Name,r.Api,r.Engine,r.Verdict,r.Build,r.Note,r.Known,(r.AC==""?Ui.Get("MainWindow.NoneListed"):r.AC),(r.UsesDlss?Ui.Get("MainWindow.Yes"):Ui.Get("MainWindow.Unknown")),(r.GameFG?Ui.Get("MainWindow.Yes"):Ui.Get("MainWindow.Unknown")))+(Current is Engine.Paid15 or Engine.Paid16?Ui.Get("MainWindow.ReportedFeatureInputs")+r.Features:"")+Ui.Get("MainWindow.ModsThatRanWellWith")+(r.Mods==""?Ui.Get("MainWindow.NoneReported"):r.Mods)));
        string match=game.RelatedReport?Ui.Get("MainWindow.RelatedWin64ReportFor")+game.Reports[0].Exe+Ui.Get("MainWindow.XboxCompatibilityIsUnconfirmed"):Ui.Get("MainWindow.MatchedLocallyByExecutableName");
        var report=game.Reports.FirstOrDefault(x=>x.Api==SelectedApi)??game.Reports.First();
        if(Dialog(Ui.Get("MainWindow.CommunityReport"),game.FileName+"\n\n"+match+"\n\n"+details+Ui.Get("MainWindow.TheReportMayUseA"),Ui.Get("MainWindow.OpenCompatibilitySite")))
            Process.Start(new ProcessStartInfo(ReportUrl(report)){UseShellExecute=true});
    }
    async void ApplyClick(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        try
        {
            if(receipt is {} r)
            {
                Working(true,Ui.Get("MainWindow.CheckingFilesAndRecentLogs"));
                string result=await Task.Run(()=>Install.Diagnostics(r));Working(false,Ui.Get("MainWindow.VerificationFinished"));
                Dialog(Ui.Get("MainWindow.InstallationCheck"),result);return;
            }
            if(IsRadeon&&!await PrepareRadeon())return;
            if(plan is not {CanInstall:true} p)return;
            var g=p.S.Game;
            string details=g.Exe+"\n\n"+p.S.Label+"   ·   "+p.S.Api+"   ·   "+(g.X64?Ui.Get("MainWindow.64Bit"):Ui.Get("MainWindow.32Bit"))+
                "\n"+string.Join("\n",p.Modules)+"\n\n"+(p.S.Engine==Engine.OptiScaler?Ui.Get("MainWindow.Strength0Scale12",p.S.Strength,p.S.Scale,p.S.Passes):"")+
                (IsRadeon?A("Consent"):p.S.Engine==Engine.HsfOnly?Ui.Get("MainWindow.ThisIsTheHSFPreview"):p.S.Series==50?Ui.Get("MainWindow.IncludesTheSelectedNVIDIARuntime"):Ui.Get("MainWindow.ThisPackageIncludesTheUnsigned"))+
                Ui.Get("MainWindow.HashChecksIdentifyTheFiles")+p.Detail;
            if(!Dialog(Ui.Get("MainWindow.Install0Files",p.Files.Count),details,Ui.Get("MainWindow.InstallPackage"),Ui.Get("MainWindow.ITrustTheseFilesAnd")))return;
            Working(true,Ui.Get("MainWindow.PreparingInstallation"));
            var progress=new Progress<string>(Tell);
            receipt=await Task.Run(()=>Install.Apply(p,progress));
            Working(false,Ui.Get("MainWindow.InstalledLaunchTheGameThen"));RenderPlan();
            Dialog(Ui.Get("MainWindow.InstallationComplete"),receipt.Instructions+"\n\n"+string.Join("\n\n",p.Notes)+Ui.Get("MainWindow.RestoreThisProfileBeforePlaying"));
        }
        catch(Exception ex){Error(ex);if(game!=null){receipt=Install.Read(game.Exe);RenderPlan();}}
    }
    async void RestoreClick(object sender,RoutedEventArgs e)
    {
        if(receipt==null||busy)return;
        if(!Dialog(Ui.Get("MainWindow.RestoreGameFolder"),receipt.Exe+Ui.Get("MainWindow.CloseTheGameFirstPilot"),Ui.Get("MainWindow.RestoreFiles")))return;
        Working(true,Ui.Get("MainWindow.RestoringOriginalFolder"));
        try
        {
            string exe=receipt.Exe;
            var progress=new Progress<string>(Tell);
            string result=await Task.Run(()=>Install.Restore(exe,progress));
            receipt=null;
            if(File.Exists(exe))ShowGame(await Task.Run(()=>Scanner.Analyze(exe,db,IsRadeon)));
            else {game=null;GameName.Text=Ui.Get("Interface.ChooseAGame");ExePath.Text=Ui.Get("MainWindow.DropAGameExecutableHere");RenderPlan();}
            Working(false,result);Dialog(Ui.Get("MainWindow.RestoreComplete"),result);
        }
        catch(Exception ex){Error(ex);}
    }
    void LaunchClick(object sender,RoutedEventArgs e)
    {
        if(receipt==null||busy)return;
        try{Install.LaunchVulkan(receipt);Tell(Ui.Get("MainWindow.StartedTheSelectedGameWith"));}
        catch(Exception ex){Error(ex);}
    }
    string PaidSubtitle(Engine e)=>Ui.Get("Engines."+e+"Subtitle",lib.Paid.VersionOf(e));
    const string LecramWebsite="https://dlss5nr.pages.dev/";
    internal string PaidSetupText()
    {
        string RowFor(Engine e)=>Ui.Get("Paid.PackagePath",Path.Combine(Local.Lib,PaidLibrary.Folder(e)),
            Ui.Get(lib.Paid.Has(e)?"Paid.Found":"Paid.Missing"));
        return Ui.Get("Paid.SetupDetails",RowFor(Engine.Paid15),RowFor(Engine.Paid16),LecramWebsite);
    }
    void PaidSetupClick(object sender,RoutedEventArgs e)
    {
        if(IsRadeon||busy)return;
        var visit=new Button{Content=Ui.Get("Paid.VisitAuthor"),ToolTip=LecramWebsite};
        visit.Click+=(_,_)=>{
            try{Process.Start(new ProcessStartInfo(LecramWebsite){UseShellExecute=true});}
            catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException){Error(ex);}
        };
        if(!Dialog(Ui.Get("Paid.Setup"),PaidSetupText(),Ui.Get("MainWindow.OpenFolder"),leftAction:visit))return;
        try
        {
            foreach(var engine in new[]{Engine.Paid15,Engine.Paid16})
                Directory.CreateDirectory(Local.In(Local.Lib,PaidLibrary.Folder(engine)));
            Process.Start(new ProcessStartInfo(Local.Lib){UseShellExecute=true});
        }
        catch(Exception ex){Error(ex);}
    }
    void LibraryInfo(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(IsRadeon){RadeonLibrary();return;}
        var info=Ui.Get("MainWindow.ComponentLibraryDetails",Local.Lib,series==50?Library.OfficialNR:Library.CompatNR,lib.ChickenPath??Ui.Get("MainWindow.ChickenImport"),lib.Hashes.Count);
        info+=Ui.Get("MainWindow.RuntimeDropFolderRequiredFiles")+"\n\n"+PaidSetupText();
        info+=Ui.Get("MainWindow.HSF013PreviewOfficial");
        if(Dialog(Ui.Get("MainWindow.ComponentLibrary"),info,Ui.Get("MainWindow.OpenFolder")))Process.Start(new ProcessStartInfo(Local.Lib){UseShellExecute=true});
    }
    async void History(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        var rows=Install.Installed().OrderByDescending(x=>x.Created).ToList();
        if(rows.Count==0){Dialog(Ui.Get("MainWindow.Installations"),Ui.Get("MainWindow.ThereAreNoActiveInstallations"));return;}
        var list=new ListBox{Background=Ink("#18202C"),Foreground=Brushes.White,BorderThickness=new Thickness(0),Padding=new Thickness(10),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        foreach(var r in rows)list.Items.Add(new ListBoxItem{Padding=new Thickness(10),Content=r.Title+(OwnProfile(r)?" · "+r.Engine:"")+"\n"+r.Exe,ToolTip=r.Exe});
        list.SelectedIndex=0;
        if(!Dialog(Ui.Get("MainWindow.Installations"),"",Ui.Get("MainWindow.OpenProfile"),content:list)||list.SelectedIndex<0)return;
        var chosen=rows[list.SelectedIndex];
        if(File.Exists(chosen.Exe))await Pick(chosen.Exe);
        else if(Directory.Exists(Path.GetDirectoryName(chosen.Exe)))
        {
            var missing=chosen.Choice?.Game??new Game(chosen.Exe,true,Api.Unknown,false,false,"",[],Ui.Get("MainWindow.MovedExecutable"));
            ShowGame(missing with {Block=Ui.Get("MainWindow.MovedExecutable")});
            GameName.Text=chosen.Title;
        }
        else Dialog(Ui.Get("MainWindow.FolderUnavailable"),Ui.Get("MainWindow.TheOriginalGameFolderIs"));
    }
    bool Dialog(string title,string text,string? confirm=null,string? consent=null,UIElement? content=null,Button? leftAction=null)
    {
        var win=new Window{Owner=this,Title=title,Width=Math.Min(760,ActualWidth-40),Height=Math.Min(ActualHeight-45,text.Length<350&&content==null?345:640),
            Background=Ink("#151C25"),Foreground=Foreground,Resources=Resources,FontSize=14,FontFamily=FontFamily,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        Chrome(win);
        var panel=new DockPanel{Margin=new Thickness(23)};
        var heading=new TextBlock{FontWeight=FontWeights.SemiBold,FontSize=21,Text=title,Margin=new Thickness(0,0,0,16)};
        DockPanel.SetDock(heading,Dock.Top);panel.Children.Add(heading);
        var footer=new DockPanel{Margin=new Thickness(0,16,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
        if(leftAction!=null)footer.Children.Add(leftAction);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        footer.Children.Add(actions);
        var close=new Button{Content=confirm==null?Ui.Get("MainWindow.Close"):Ui.Get("MainWindow.Cancel"),IsCancel=true,MinWidth=86};actions.Children.Add(close);
        if(confirm!=null)
        {
            var ok=new Button{Content=confirm,Style=(Style)FindResource("primary"),Margin=new Thickness(10,0,0,0),IsEnabled=consent==null};
            ok.Click+=(_,_)=>win.DialogResult=true;actions.Children.Add(ok);
            if(consent!=null)
            {
                var agree=new CheckBox{Content=new TextBlock{Text=consent,TextWrapping=TextWrapping.Wrap},Margin=new Thickness(0,16,0,0)};
                agree.Click+=(_,_)=>ok.IsEnabled=agree.IsChecked==true;
                DockPanel.SetDock(agree,Dock.Bottom);panel.Children.Add(agree);
            }
        }
        panel.Children.Add(content??new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Ink("#10161E"),Foreground=Ink("#D7E5F1"),BorderThickness=new Thickness(0),Padding=new Thickness(14),FontSize=14});
        win.Content=panel;return win.ShowDialog()==true;
    }
}

static class Program
{
    internal static string Report(Exception error,string context)
    {
        var cause=error.GetBaseException();
        var summary=$"{cause.GetType().Name} (0x{cause.HResult:X8})\n{cause.Message}".Trim();
        try
        {
            Directory.CreateDirectory(Local.State);
            var log=Path.Combine(Local.State,"errors.log");
            File.AppendAllText(log,$"{DateTimeOffset.Now:O}  {typeof(Program).Assembly.GetName().Version}  {context}\n{error}\n\n");
            return summary+"\n\n"+log;
        }
        catch(Exception){return summary;}
    }
    [STAThread]public static int Main(string[] args)
    {
        var app=new Application();
        MainWindow? w=null;
        try
        {
            app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("Scrollbars.xaml",UriKind.Relative)});
            app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("ToolTips.xaml",UriKind.Relative)});
            if(args.Length==2 && args[0] is "--self-test" or "--preview-test"){ Local.Root=Path.GetFullPath(args[1]); Testing.Run(args[0]=="--preview-test"); return 0; }
            if(args is ["--benchmark-test"])
            {
                var gpu=GpuDevice.Current;
                var probe=Probe.Run(gpu.Amd?gpu.Name:MainWindow.CardModel(gpu.Name),gpu.Amd);
                Console.WriteLine(probe);
                return probe.GpuGBs>0?0:2;
            }
            var device=GpuDevice.Current;

            Local.PrepareLibrary(Local.Root);
            if(device.Amd||MainWindow.Series(device.Name)>0)RuntimePack.PrepareOffline(device.Amd,Local.Lib);
            bool fetch=!device.Amd&&RuntimePack.Prepare(MainWindow.Series(device.Name),Local.Lib);
            w=new MainWindow(device);
            if((RuntimePack.External||RuntimePack.Bundled)&&!RuntimePack.Offline)w.Loaded+=async(_,_)=>{
                await w.RepairRuntimes();
                if(!w.IsVisible)return;
                if(fetch)await w.PrepareCommunity();
                if(w.IsVisible)await w.PrepareEngines();
            };
            if(args.Length==1)w.Loaded+=async(_,_)=>await w.Pick(args[0]);
            return app.Run(w);
        }
        catch(Exception e)
        {
            if(args.FirstOrDefault() is "--self-test" or "--preview-test" or "--benchmark-test"){Console.Error.WriteLine(e);return 1;}
            var details=Report(e,w?.SelectionContext??"Startup");
            var failure=new Window{Title=Ui.Get("Interface.DLSS5Pilot"),Width=510,SizeToContent=SizeToContent.Height,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=new SolidColorBrush(Color.FromRgb(21,28,37)),
                Foreground=Brushes.White,FontFamily=new FontFamily("Segoe UI"),FontSize=14};
            var panel=new StackPanel{Margin=new Thickness(24)};
            panel.Children.Add(new TextBlock{Text=Ui.Get("MainWindow.CannotContinue"),FontSize=20,TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(new TextBlock{Text=details,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,16)});
            var close=new Button{Content=Ui.Get("MainWindow.Close"),IsCancel=true,IsDefault=true,Padding=new Thickness(18,8,18,8),
                HorizontalAlignment=HorizontalAlignment.Right,Background=new SolidColorBrush(Color.FromRgb(124,231,192))};
            close.Click+=(_,_)=>failure.Close();
            panel.Children.Add(close);failure.Content=panel;failure.ShowDialog();return 1;
        }
    }
}
