using Microsoft.Win32;
using System.Windows;

namespace Dlss5Pilot;

public partial class MainWindow
{
    static string A(string key,params object[] values)=>Ui.Get("Radeon."+key,values);
    int RadeonMultiplier=>Math.Max(1,RadeonFactor.SelectedIndex+1);
    RadeonTuning RadeonSelection=>new(RenoMode.IsChecked==true,SilverModel.IsChecked==true,
        Passes.SelectedIndex+1,(int)Scale.Value,(int)Strength.Value);
    bool OwnProfile(Receipt r)=>IsRadeon==(r.Choice?.Engine==Engine.Amd||r.Engine=="DLSSNR-AMD");
    bool RadeonEligible=>game!=null&&Radeon.Supported(game,SelectedApi,radeon!.Rdna)&&
        (receipt==null||receipt is {Complete:true,Choice.Engine:Engine.Amd});

    void InitRadeon()
    {
        Title=A("Title");
        CompatibilityHeading.Visibility=Verdict.Visibility=Note.Visibility=ReportButton.Visibility=
            SearchApi.Visibility=CacheInfo.Visibility=Visibility.Collapsed;
        ApiCaption.Style=(Style)FindResource("h");
        GpuTitle.Text=radeon!.Name;
        GeForceEngines.Visibility=GenCard.Visibility=NativeBox.Visibility=PreSr.Visibility=
            NameGuide.Visibility=ExportFiles.Visibility=Issue.Visibility=Visibility.Collapsed;
        RadeonModes.Visibility=RadeonOptions.Visibility=RadeonPassLabel.Visibility=Visibility.Visible;
        RadeonBadge.Text=A(radeon.Rdna==4?"Supported":radeon.Rdna==3?"Experimental":"UnsupportedCard");
        EngineHeading.Text=A("Modes");
        WelcomeDetail.Text=A("Welcome");
        PerfIntro.Text=A("PerfIntro");
        PerfLimits.Text=A("Limits");
        PresetTitle.Text=A("Preset");
        Preset.ItemsSource=new[]{Ui.Get("MainWindow.Performance"),Ui.Get("MainWindow.Balanced"),A("Full"),Ui.Get("MainWindow.Custom")};
        Preset.SelectedIndex=2;
        Strength.Value=Scale.Value=100;
        RadeonFactor.ItemsSource=new[]{A("Off"),"2×","3×","4×"};
        RadeonFactor.SelectedIndex=0;
    }

    void SetRadeonPreset()
    {
        guard=true;
        try
        {
            (Strength.Value,Scale.Value)=Preset.SelectedIndex switch{0=>(70d,50d),1=>(80d,75d),_=>(100d,100d)};
            Passes.SelectedIndex=0;
        }
        finally{guard=false;}
        RenderPlan();
    }

    void SelectRadeonGame(Game g)
    {
        var settings=receipt?.Choice;
        var api=settings?.Engine==Engine.Amd?settings.Api:g.Api;
        ApiBox.SelectedIndex=api>Api.Vulkan||api==Api.DX12&&!g.X64?0:(int)api;
        var t=settings?.RadeonSetup??new RadeonTuning();
        RenoMode.IsChecked=t.Reno;ClassicMode.IsChecked=!t.Reno;
        SmallModel.IsChecked=!t.Silver;SilverModel.IsChecked=t.Silver;
        Strength.Value=t.Strength;Scale.Value=t.Scale;Passes.SelectedIndex=t.Passes-1;
        Preset.SelectedIndex=(t.Strength,t.Scale,t.Passes) switch{(70,50,1)=>0,(80,75,1)=>1,(100,100,1)=>2,_=>3};
        RadeonFactor.SelectedIndex=0;
    }

    void RenderRadeon()
    {
        FilterApis();
        var t=RadeonSelection;
        bool managed=receipt!=null,eligible=RadeonEligible;
        EngineCard.IsEnabled=Networks.IsEnabled=ApiBox.IsEnabled=!managed&&SupportedGpu;
        RadeonFactor.IsEnabled=SupportedGpu;
        StrengthText.Text=Ui.Get("MainWindow.Percentage",t.Strength);
        ScaleText.Text=Ui.Get("MainWindow.Percentage",t.Scale);
        string mode=A(t.Reno?"Reno":"Classic"),model=A(t.Silver?"Silver":"Small");
        HelpEngine.Text=A("Profile",mode,model);
        BestFor.Text=A(t.Reno?"RenoGuide":"ClassicGuide");
        Hotkeys.Text=A(t.Reno?"RenoKeys":"ClassicKeys");
        Tuning.Text=A("Tuning",Passes.SelectedItem!,t.Scale,t.Strength);
        FlowHelp.Text=A("Flow");
        ShowTags(A("Tags",mode,model));
        Packages.Children.Clear();
        PackageTitle.Text=managed?Ui.Get("MainWindow.Installation"):Ui.Get("Interface.InstallPreview");
        Restore.Visibility=ShowIf(managed);
        Submit.Content=managed?Ui.Get("MainWindow.CheckInstallation"):Ui.Get("Interface.ReviewInstallation");
        Submit.IsEnabled=ViewFiles.IsEnabled=managed||eligible;
        Warning.Foreground=orange;
        if(receipt is {} r)
        {
            foreach(string module in r.Modules)Row(module);
            Estimate.Text=Ui.Get("MainWindow.0ManagedFiles1",r.Entries.Count,r.Api);
            Warning.Text=r.Complete?r.Instructions:Ui.Get("MainWindow.InterruptedInstallUseRestoreTo");
            return;
        }
        if(game is {Block.Length:>0})
        {
            Warning.Foreground=red;
            Warning.Text=Ui.Get("MainWindow.Blocked")+game.Block;
            Estimate.Text="";
            return;
        }
        Row(A("Engine",Radeon.Release,mode),!eligible);
        Row(A("FeederRoute",SelectedApi switch{Api.DX9=>A("Dxvk"),Api.Vulkan=>A("Layer"),Api.Unknown=>A("Feeder"),_=>A("Dxgi")}),!eligible);
        Row(A("Model",model,Passes.SelectedItem!),!eligible);
        Warning.Text=game!=null&&!eligible?A("Choose"):A("FirstUse");
        Estimate.Text=game==null?Ui.Get("MainWindow.SelectAGameToSee"):eligible?A("Preview"):"";
    }

    async Task<bool> PrepareRadeon()
    {
        if(busy||game is not {} g||!RadeonEligible||receipt!=null)return false;
        var api=SelectedApi;
        var tuning=RadeonSelection;
        int family=radeon!.Rdna;
        Working(true,A("Working"));
        try
        {
            string? source=null;
            bool readyModels=await Task.Run(Radeon.ModelsReady);
            if(!readyModels||!File.Exists(Local.In(Radeon.Root,Radeon.Archive(g.X64))))
            {
                if(!Dialog(A("Review"),A(readyModels?"Download":(RuntimePack.Bundled||RuntimePack.External)?"Automatic":"Intro"),A("Continue")))return false;
                if(!readyModels&&!RuntimePack.Bundled&&!RuntimePack.External&&!File.Exists(Local.In(Local.Lib,RuntimePack.Official)))
                {
                    var dlg=new OpenFileDialog{Title=A("Source"),Filter="nvngx_dlssnr.dll|nvngx_dlssnr.dll"};
                    if(dlg.ShowDialog(this)!=true)return false;
                    source=dlg.FileName;
                }
            }
            plan=await Task.Run(async()=>{
                await Radeon.Download(g.X64);
                if(source!=null)Radeon.PrepareModels(g.X64,source);
                else if(!readyModels)
                {
                    using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(15));
                    if(RuntimePack.External)
                        RuntimePack.Recover(Local.Lib,RuntimePack.Missing(Local.Lib,0,true),Local.Root,timeout.Token);
                    RuntimePack.PrepareModels(g.X64,Local.In(Radeon.Root,"source-"+Guid.NewGuid().ToString("N")));
                }
                return Plan.ForRadeon(g,api,family,tuning);
            });
            Estimate.Text=Ui.Get("MainWindow.0Files1MB",plan.Files.Count,$"{plan.Files.Sum(a=>a.Size)/1048576d:N1}");
            Warning.Text=plan.CanInstall?A("Ready",plan.Files.Count):plan.Errors.FirstOrDefault()??A("Conflict");
            if(!plan.CanInstall)Dialog(A("Conflict"),plan.Detail);
            return plan.CanInstall;
        }
        catch(Exception ex){Error(ex);return false;}
        finally{if(busy)Working(false,Ui.Get("Interface.ReadyOfflineSinglePlayerGames"));}
    }

    void RadeonLibrary()
    {
        if(!Dialog(Ui.Get("Interface.Library"),A("Library",Radeon.Release,Radeon.Root),Ui.Get("MainWindow.OpenFolder")))return;
        try
        {
            Directory.CreateDirectory(Radeon.Root);
            Process.Start(new ProcessStartInfo(Radeon.Root){UseShellExecute=true});
        }
        catch(Exception ex){Error(ex);}
    }
    (FrameworkElement Element,string Title,string Body)[] RadeonTour()=>[
        (TargetCard,Ui.Get("Tour.GameTitle"),Ui.Get("Tour.GameBody")),
        (CompatCard,Ui.Get("Interface.GraphicsAPI"),A("TourApi")),
        (RenoMode,A("Reno"),A("RenoGuide")),
        (ClassicMode,A("Classic"),A("ClassicGuide")),
        (Preset,A("Preset"),A("TourPreset")),
        (ModelSliders,Ui.Get("Interface.ModelResolution"),A("TourSliders")),
        (Passes,A("Passes"),A("TourPasses")),
        (Networks,A("Network"),A("TourNetwork")),
        (SmallModel,A("Small"),A("TourSmall")),
        (SilverModel,A("Silver"),A("TourSilver")),
        (RadeonFactor,A("Factor"),A("TourFactor")),
        (PreviewCard,Ui.Get("Tour.ReviewTitle"),A("TourReview")),
        (HelpCard,Ui.Get("Tour.HelpTitle"),A("Flow")),
        (PerformanceHeading,P("Title"),A("TourPerf")),
        (BaselineInput,Ui.Get("Tour.BaseTitle"),Ui.Get("Tour.BaseBody")),
        (FpsGoal,Ui.Get("Tour.GoalTitle"),Ui.Get("Tour.GoalBody")),
        (CostTile,Ui.Get("Tour.CostTitle"),Ui.Get("Tour.CostBody")),
        (OutputTile,Ui.Get("Tour.OutputTitle"),Ui.Get("Tour.OutputBody")),
        (CaptureTile,Ui.Get("Tour.CaptureTitle"),A("TourCapture")),
        (HistoryButton,Ui.Get("Tour.RestoreTitle"),Ui.Get("Tour.RestoreBody"))
    ];
}
