using System.Windows;

namespace Dlss5Pilot;

public partial class MainWindow
{
    internal static readonly (int W,int H)[] Sizes=[(1280,720),(1920,1080),(2560,1440),(3440,1440),(3840,2160),(5120,1440),(7680,4320)];
    static readonly int[] Goals=[60,75,90,100,120,144,165,180,240,360];
    Hardware hardware=Testing.Scratch==null?Hardware.Read():new("Example processor",16,32,18);
    Probe? probe;
    string? scenarioGame;

    bool example=true;
    internal static string CardModel(string title)=>Regex.Match(title,@"RTX\s*\d{4}(\s+(Ti|SUPER|Laptop GPU))*",RegexOptions.IgnoreCase).Value;
    string CardName=>radeon?.Name??CardModel(GpuTitle.Text);
    static string P(string key,params object[] values)=>Ui.Get("Performance."+key,values);

    void InitPerformance()
    {
        InitCapture();
        InitReports();
        PixelSize.ItemsSource=Sizes.Select(s=>$"{s.W} × {s.H}").ToArray();
        PixelSize.SelectedIndex=2;
        FpsGoal.ItemsSource=Goals.Select(n=>P("Fps",n)).ToArray();
        FpsGoal.SelectedIndex=5;
        BaseRate.ValueChanged+=(_,_)=>{if(restoring)return;usingSamples=false;example=false;MeasuredCost.Value=0;RenderPerformance();};
        PixelSize.SelectionChanged+=(_,_)=>{example=true;RenderPerformance();};
        FpsGoal.SelectionChanged+=(_,_)=>RenderPerformance();
        MeasuredCost.ValueChanged+=(_,_)=>{if(!restoring){usingSamples=false;RenderPerformance();}};
        ProbeInfo.Text=P("IntroProbe");
    }
    void JumpToPerformance(object sender,RoutedEventArgs e)=>PerformanceCard.BringIntoView();
    void TogglePerformance(object sender,RoutedEventArgs e)
    {
        bool open=PerformanceDetails.Visibility!=Visibility.Visible;
        PerformanceDetails.Visibility=ShowIf(open);
        AdvancedButton.Content=P(open?"Less":"More");
        if(open){PerformanceDetails.UpdateLayout();PerformanceDetails.BringIntoView();}
    }

    bool probeBusy;
    async void RunProbe(object sender,RoutedEventArgs e)
    {
        if(!ProbeButton.IsEnabled||!SupportedGpu)return;
        probeBusy=true;UpdateCapture();
        ProbeInfo.Text=P("Running");
        string card=CardName;
        try
        {
            probe=await Task.Run(()=>Probe.Run(card,IsRadeon));
            hardware=Hardware.Read();
            ProbeInfo.Text=P("Results",probe.CpuMs.ToString("F1"),probe.RamGBs.ToString("F1"),
                probe.GpuGBs>0?P("Speed",probe.GpuGBs.ToString("F1")):IsRadeon?A("Missing"):P("Missing"));
            RenderPerformance();
        }
        catch(Exception){ProbeInfo.Text=P("Failed");}
        finally{probeBusy=false;UpdateCapture();}
    }

    void RenderPerformance()
    {
        if(!ready||restoring||PixelSize.SelectedIndex<0||FpsGoal.SelectedIndex<0)return;
        bool opt=Current is Engine.OptiScaler or Engine.Amd,nr=Current!=Engine.HsfOnly;
        double scale=opt?Scale.Value/100:1;
        var (w,h)=Sizes[PixelSize.SelectedIndex];
        int target=Goals[FpsGoal.SelectedIndex];
        int passes=!nr?0:opt?Math.Max(1,Passes.SelectedIndex+1):1;
        bool manual=!IsRadeon&&MFG.IsChecked==true&&Factor.Visibility!=Visibility.Visible;
        int factor=IsRadeon?RadeonMultiplier:MFG.IsChecked==true?(manual?1:Multiplier):FG.IsChecked==true?2:1;
        SyncProfile(w,h,passes,factor);
        profile=MatchProfile(w,h,passes,factor);
        if(pending!=null&&pending.Profile!=profile)ReportReady(null);
        scenarioGame=game?.Exe;
        ResumeButton.Visibility=ShowIf(!usingSamples&&calibration?.Samples.Length>0);
        double fps=usingSamples?calibration!.Baseline:BaseRate.Value;
        double pixels=w*h*scale*scale;
        double cost=(.73+.507*pixels/1e6)*(probe?.RelativeCost??1);
        if(probe is {GpuGBs:>0})cost+=pixels*8/(probe.GpuGBs*1e6);
        if(MeasuredCost.Value>0)cost=MeasuredCost.Value;
        var result=FrameEstimate.For(fps,cost,passes,factor);
        double? measuredOutput=null;
        bool projected=!usingSamples&&!example&&MeasuredCost.Value==0&&calibration?.Samples.Length>0;
        if(projected)
        {
            result=calibration!.Project(fps,factor,generationKey);
            cost=nr?(1000/result.Average-1000/fps)/passes:0;
            ProfileStatus.Text=P("Projected",calibration.Samples.Length);
        }
        if(usingSamples)
        {
            var profile=calibration!;
            var runs=profile.Samples;
            measuredOutput=profile.OutputFor(generationKey);
            result=new(profile.Rendered,runs.Min(x=>x.Rendered),runs.Max(x=>x.Rendered),measuredOutput??profile.Rendered*factor);
            cost=nr?profile.Delta/passes:0;
        }
        var match=example&&!usingSamples&&!projected&&MeasuredCost.Value==0&&!manual&&profile!=null
            ?community.FirstOrDefault(x=>x.Profile==profile):null;
        if(match!=null)
        {
            fps=match.Base;
            result=new(match.Rendered,match.Rendered,match.Rendered,match.Output>0?match.Output:match.Rendered*factor);
            cost=nr?(1000/result.Average-1000/fps)/passes:0;
        }
        BaseLabel.Text=P(example&&match==null?"Example":"Fps",fps.ToString("0.##"));
        AverageValue.Text=P("Fps",result.Average.ToString("F0"));
        AverageDetail.Text=usingSamples?P("Observed",result.Low.ToString("0.#"),result.High.ToString("0.#")):nr?P("Range",result.Low.ToString("F0"),result.High.ToString("F0")):P("BaseOnly");
        CostValue.Text=nr?P("Ms",(passes*cost).ToString("F1")):"—";
        CostDetail.Text=projected&&nr?P("ProjectedDelta"):usingSamples&&nr?P("Delta"):nr?P("Source",passes,MeasuredCost.Value>0?P("Manual"):IsRadeon?A("Example"):P(probe is {GpuGBs:>0}?"Scaled":"Reference")):P("NoNr");
        bool predictedOutput=projected&&calibration!.OutputFor(generationKey).HasValue;
        OutputTitle.Text=P(measuredOutput.HasValue?"MeasuredOutput":predictedOutput?"ProjectedOutput":"Output");
        OutputValue.Text=manual?"—":P("Fps",result.Output.ToString("F0"));
        OutputDetail.Text=manual?P("ManualFactor"):measuredOutput.HasValue?P("MeasuredFactor",factor):predictedOutput?P("PredictedFactor",factor):factor>1?P("Ceiling",factor):P("Off");
        GpuValue.Text=CardName.Length>0?CardName:P("Unknown");
        GpuDetail.Text=IsRadeon?RadeonBadge.Text:probe is {GpuGBs:>0}?P("Ratio",probe.RelativeCost.ToString("F2")):P("NoProbe");
        CpuValue.Text=hardware.Cpu.Length>0?hardware.Cpu:P("Unknown");
        CpuDetail.Text=P("Threads",hardware.Threads);
        RamValue.Text=hardware.Total>0?P("GiB",hardware.Total.ToString("F1")):"—";
        RamDetail.Text=hardware.Total>0?P("Free",hardware.Free.ToString("F1")):P("Unknown");
        // Compare like-for-like displayed values, including generated output when available.
        double displayed=Math.Round(result.Output);
        bool below=(!example||match!=null)&&!manual&&displayed<target;
        OutputBadge.Visibility=ShowIf(below);
        OutputTile.BorderBrush=below?orange:Ink("#2D3844");
        OutputTile.ToolTip=below?P("Shortfall",displayed,target,target-displayed):P("OutputTip");
        RamBadge.Visibility=ShowIf(hardware.Pressure);
        RamTile.BorderBrush=hardware.Pressure?red:Ink("#2D3844");
        NrDetails.Visibility=ShowIf(nr);
        CostLabel.Text=usingSamples?P("Median"):MeasuredCost.Value>0?P("Ms",MeasuredCost.Value.ToString("F1")):P("Auto");
        PassRates.Text=usingSamples||projected?P(projected?"ProjectedRuns":"MeasuredRuns",passes,result.Average.ToString("0.#")):string.Join("       ",Enumerable.Range(1,3).Select(i=>P("Pass",i,FrameEstimate.For(fps,cost,i,1).Average.ToString("F0"))));
        if(match!=null)
        {
            AverageDetail.Text=CostDetail.Text=ProfileStatus.Text=R("Source",match.Count);
            PassRates.Text=R("Estimate");
            if(match.Output>0)OutputDetail.Text=R("Source",match.Count);
        }
        if(IsRadeon)
        {
            string adviceKey=game==null?"Pick":!RadeonEligible?"CheckApi":example&&match==null?"Baseline":result.Average<55?"Lower":
                below?"Adjust":measuredOutput.HasValue?"Measured":factor>1?"Ceiling":"Enough";
            PerfAdvice.Text=(hardware.Pressure?P("Pressure")+" ":"")+(below?P("Over",target-displayed,target)+" ":"")+A(adviceKey);
            return;
        }
        bool gl=SelectedApi==Api.OpenGL;
        bool native=NativeFg.IsChecked==true||((Current is Engine.Paid15 or Engine.Paid16)&&game?.OffersFg(SelectedApi)==true);
        bool two=hsfFactors?gl||series!=40:FG.IsEnabled||native;
        bool multi=!gl&&(MFG.IsEnabled||MFG.IsChecked==true);
        int suggestion=result.Suggest(target,two,multi,paidSelected?6:4);
        string advice=game==null?"Choose":plan?.CanInstall!=true?"Blocked":
            result.Average<55?(nr?"Slow":"SlowBase"):result.Average>=target?"Enough":
            suggestion==2&&native&&!hsfFactors?"Native":suggestion>1?"Suggest":"Unavailable";
        PerfAdvice.Text=(hardware.Pressure?P("Pressure")+" ":"")+(below?P("Over",target-displayed,target)+" ":"")+P(advice,suggestion);
        if(measuredOutput.HasValue&&!below)PerfAdvice.Text=P("GoalMet",factor,target)+" "+PerfAdvice.Text;
        if(advice=="Slow"&&fps>=55&&!native&&HsfOnly.IsEnabled&&Plan.HsfIssue(Engine.HsfOnly,SelectedApi,game!.X64,false,false)=="")
            PerfAdvice.Text+=" "+P("Alternative");
    }
}
