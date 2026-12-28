using System.Windows;
namespace Dlss5Pilot;

public partial class MainWindow
{
    internal static string KnownIssue(Engine engine,Game? g,Api api,bool warp)
    {
        if(engine is not (Engine.Paid15 or Engine.Paid16))return "";
        string name=Regex.Replace((g?.Name+" "+g?.FileName+" "+g?.Folder).ToLowerInvariant(),"[^a-z0-9]","");
        bool Match(params string[] labels)=>labels.Any(name.Contains);
        var notes=new List<string>();
        if(engine==Engine.Paid15)
        {
            if(api==Api.Vulkan&&Match("baldursgate3","bg3"))notes.Add(Ui.Get("Advice.VulkanMayCrashAtStartup"));
            if(Match("deathstranding","dsdeathstranding","dsdcexe"))notes.Add(Ui.Get("Advice.TheEpicDirectorSCut"));
        }
        else
        {
            if(Match("deathstranding","dsdeathstranding","dsdcexe"))notes.Add(Ui.Get("Advice.TheEpicDirectorSCut"));
            if(Match("gtav_enhanced","gtavenhanced","grandtheftautovenhanced"))notes.Add(Ui.Get("Advice.GtaNative"));
            if(api==Api.DX12&&Match("rdr2","reddeadredemption2"))notes.Add(Ui.Get("Advice.RdrLoad"));
            if(Match("deeprockgalactic","fsdwin"))notes.Add(Ui.Get("Advice.FrameWarpCanLeaveOutlines"));
            if(warp)notes.Add(Ui.Get("Advice.NativeFGFrameWarpRequires"));
        }
        if(engine==Engine.Paid16&&(Match("controldx","controlexe","controlultimate")||g?.Name=="Control"))notes.Add(Ui.Get("Advice.NRFrameGenerationCanStutter"));
        return notes.Count==0?"":Ui.Get("Advice.KnownIssues")+string.Join(" ",notes);
    }

    void JumpToGuide(object sender,RoutedEventArgs e)=>HelpCard.BringIntoView();
    void ShowTags(string features)
    {
        FeatureTags.Children.Clear();
        foreach(var feature in features.Split('|',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
            FeatureTags.Children.Add(new System.Windows.Controls.Border{
                Background=Ink("#1D3536"),CornerRadius=new CornerRadius(5),Padding=new Thickness(9,4,9,4),Margin=new Thickness(0,0,7,5),
                Child=new System.Windows.Controls.TextBlock{Text=feature,Foreground=Accent,FontSize=13,TextWrapping=TextWrapping.Wrap}});
    }
    void Explain()
    {
        bool turkey=Current==Engine.Turkey,hsf=Current==Engine.HsfOnly||Hsf.IsChecked==true;
        TurkeyPanel.Visibility=ShowIf(turkey);
        TurkeyScaling.Visibility=ShowIf(turkey);
        int p=(int)Stage.Value;
        StageTitle.Text=Ui.Get("Advice.FirstPass")+Plan.StageNames[p]+(p==2?Ui.Get("Advice.Recommended"):"");
        StageHelp.Text=p switch{
            0=>Ui.Get("Advice.LowerCostNRWorksOn"),
            1=>Ui.Get("Advice.HigherCostNRWorksOn"),
            _=>Ui.Get("Advice.BestStartingPointTreatThe")};
        Issue.Text=KnownIssue(Current,game,SelectedApi,FrameWarp.IsChecked==true);
        Issue.Visibility=ShowIf(Issue.Text!="");
        NameGuide.Visibility=ShowIf(receipt?.Entries.Any(e=>e.File=="NAME_AVAILABLE.txt")==true);
        Hotkeys.Text=Current switch{
            Engine.OptiScaler when game?.X64==false || SelectedApi is Api.DX10 or Api.OpenGL=>Ui.Get("Advice.AltCFeederControlsHome"),
            Engine.OptiScaler=>Ui.Get("Advice.InsertOptiScalerMenuDLSSNR"),
            Engine.ShortFuse=>Ui.Get("Advice.HomeReShadeRenoDXDLSSAdvanced"),
            Engine.Lecram=>Ui.Get("Advice.HomeReShadeDLSS5Neural"),
            Engine.Chicken=>Ui.Get("Advice.HomeDeepFriedChickenSetup"),
            Engine.Turkey=>Ui.Get("Advice.HomeStuffedTurkeyNeuralRendering"),
            Engine.HsfOnly=>Ui.Get("Advice.HomeHSFFRAMEGENF7"),
            _=>Ui.Get("Advice.HomeOrAltShiftN")};
        if(Current is Engine.ShortFuse or Engine.Lecram){
            if(Dlss.IsChecked!=true||Current==Engine.ShortFuse&&SelectedApi!=Api.DX12)Hotkeys.Text+=Ui.Get("Advice.AltCFeeder");
            if(hsf)Hotkeys.Text+=Ui.Get("Advice.HomeHSFF7CyclesMultiplier");
            else if(FG.IsChecked==true||MFG.IsChecked==true)Hotkeys.Text+=Ui.Get("Advice.CtrlHomeMFGUnlock");
        }
        if(Current==Engine.Chicken&&NativeFg.IsChecked==true&&MFG.IsChecked==true)Hotkeys.Text+=Ui.Get("Advice.CtrlHomeMFGUnlock");
        if(Current is Engine.Paid15 or Engine.Paid16 && series==40&&game!=null&&MFG.IsChecked==true)
            Hotkeys.Text+="     "+Ui.Get(UnlockChoice.For(game,SelectedApi).Dash?"Unlock.DashKeys":"Unlock.RenoKeys");
        string engine=Current switch{Engine.HsfOnly=>"Hsf",_=>Current.ToString()};
        bool legacy=Current==Engine.OptiScaler&&(game?.X64==false||SelectedApi is Api.DX10 or Api.OpenGL);
        string prefix="EngineGuide."+(legacy?"Legacy":engine);
        HelpEngine.Text=Ui.Get("Engines."+engine+"Title")+(Current is Engine.Paid15 or Engine.Paid16?"  ·  "+Ui.Get("Engines."+engine+"Subtitle"):"");
        BestFor.Text=Ui.Get(prefix+"Best");
        Tuning.Text=Ui.Get(prefix+"Settings");
        ShowTags(Ui.Get(prefix+"Features"));
        FlowHelp.Text=Ui.Get(prefix+"Tip");
        if(turkey)
        {
            Tuning.Text=StageTitle.Text+" · "+StageHelp.Text;
            FlowHelp.Text=Ui.Get("EngineGuide.TurkeySettings")+"\n\n"+FlowHelp.Text;
            if(SelectedApi is Api.Vulkan or Api.DX9 or Api.DX12)
                FlowHelp.Text+="\n\n"+Ui.Get(SelectedApi==Api.DX12?"EngineGuide.TurkeyNative":"EngineGuide.TurkeyVk");
        }
        if(hsf&&SelectedApi!=Api.Unknown&&SelectedApi!=Api.DX10)FlowHelp.Text+=" "+(
            (SelectedApi!=Api.DX12||Dlss.IsChecked!=true?
                Ui.Get("Advice.AutomaticFlow")+(lib.Launchpad?Ui.Get("Advice.IMMERSELaunchPad"):Ui.Get("Advice.LumeniteKernel"))+Ui.Get("Advice.IsEnabledFirstInThe"):Ui.Get("Advice.HSFUsesDLSSMotionAnd"))+
                Ui.Get("Advice.DisableNativeFGReLimiterIs"));
        else if(SelectedApi==Api.DX10&&legacy)FlowHelp.Text+=" "+Ui.Get("Advice.TheGeneratedPresetEnablesLumenite");
        else if(Current is Engine.Lecram or Engine.ShortFuse && (Dlss.IsChecked!=true||Current==Engine.ShortFuse&&SelectedApi!=Api.DX12))
            FlowHelp.Text+=" "+Ui.Get("Advice.WhenFeederIsRequiredThe");
    }
    void NamesClick(object sender,RoutedEventArgs e)
    {
        try
        {
            if(game==null)return;
            var file=plan?.Files.FirstOrDefault(f=>f.Target=="NAME_AVAILABLE.txt");
            string text=file?.Bytes!=null?Encoding.UTF8.GetString(file.Bytes):File.ReadAllText(Local.In(game.Folder,"NAME_AVAILABLE.txt"));
            Dialog(Ui.Get("Advice.TurkeyProxyNames"),text);
        } catch(Exception ex){Error(ex);}
    }
}
