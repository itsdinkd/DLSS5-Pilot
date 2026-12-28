using System.Windows;
using System.Windows.Controls;

namespace Dlss5Pilot;

internal sealed partial class RadeonWindow
{
    readonly StackPanel bench=new();
    readonly TextBlock instruction=Copy(""),reading=Copy(""),shareHelp=Copy("");
    readonly WrapPanel share=new();
    readonly Button capture=ActionButton("Run"),upload=ActionButton("Api"),save=ActionButton("Api");
    readonly Hardware hardware=Hardware.Read();
    CommunityEstimate[] estimates=[];
    string card="";
    int size=2;
    double baseline;
    BenchmarkReport? report;
    CancellationTokenSource? measuring;
    void InitBench(string name)
    {
        card=name;
        body.Children.Add(bench);
        bench.Children.Add(Copy(Ui.Get("Capture.Title"),18));
        bench.Children.Add(Copy(T("Resolution")));
        var choices=new WrapPanel();
        bench.Children.Add(choices);
        for(int i=0;i<MainWindow.Sizes.Length;i++)
        {
            int index=i;
            var b=ActionButton("Api");
            var (w,h)=MainWindow.Sizes[i];
            b.Content=w+" × "+h;
            b.Click+=(_,_)=>{size=index;ResetReading();};
            choices.Children.Add(b);
        }
        bench.Children.Add(reading);bench.Children.Add(instruction);
        capture.Click+=async(_,_)=>await Measure();
        bench.Children.Add(capture);
        shareHelp.Text=Ui.Get("Reports.Help");
        bench.Children.Add(shareHelp);bench.Children.Add(share);
        upload.Content=Ui.Get("Reports.Upload");save.Content=Ui.Get("Reports.Export");
        share.Children.Add(upload);share.Children.Add(save);
        upload.Click+=async(_,_)=>{
            if(report is not {} pending||ReportService.Endpoint==null)return;
            upload.IsEnabled=false;
            try{await ReportService.Submit(pending);if(report==pending)instruction.Text=Ui.Get("Reports.Sent");}
            catch{if(report==pending){instruction.Text=Ui.Get("Reports.Failed");upload.IsEnabled=true;}}
        };
        save.Click+=(_,_)=>{
            if(report==null)return;
            var dlg=new Microsoft.Win32.SaveFileDialog{FileName="pilot-benchmark.json",Filter="JSON|*.json"};
            if(dlg.ShowDialog(this)!=true)return;
            try{Local.Save(dlg.FileName,JsonSerializer.Serialize(report,Local.Json));}
            catch{instruction.Text=Ui.Get("Performance.WriteError");}
        };
        if(ReportService.Endpoint!=null&&Testing.Scratch==null)
            Loaded+=async(_,_)=>{
                try{estimates=await ReportService.Read();if(bench.IsVisible&&baseline==0&&report==null&&!busy)ResetReading();}
                catch{reading.Text=Ui.Get("Reports.Offline");}
            };
    }
    void ShowBench(Receipt receipt)
    {
        if(receipt is not {Complete:true,Choice.Engine:Engine.Amd}||game==null)return;
        api=receipt.Choice.Api;
        if(!Radeon.Supported(game,api,family))return;
        bench.Visibility=Visibility.Visible;
        ResetReading();
    }
    ReportProfile? AmdProfile()
    {
        var (w,h)=MainWindow.Sizes[size];
        return ReportProfile.Create(game!,card,hardware,Engine.Amd,api,w,h,1,100,0,
            (game!.X64?256:0)|(game.XboxPackage!=null?512:0),1,0);
    }
    string AmdKey()
    {
        var (w,h)=MainWindow.Sizes[size];
        return Calibration.Identity(game!,Engine.Amd,api,card,w,h,Radeon.Release);
    }
    void ResetReading()
    {
        report=null;baseline=0;
        share.Visibility=shareHelp.Visibility=Visibility.Collapsed;
        var (w,h)=MainWindow.Sizes[size];
        instruction.Text=T("Start");
        var profile=AmdProfile();
        string result=Ui.Get("Reports.NoData");
        try
        {
            var local=Calibration.Read(AmdKey());
            if(local.Samples.Length>0)result=T("Saved",Math.Round(local.Baseline),Math.Round(local.Rendered));
            else if(estimates.FirstOrDefault(e=>e.Profile==profile) is {} estimate)
                result=T("Forecast",estimate.Rendered,estimate.Count);
        }
        catch{result=Ui.Get("Performance.ReadError");}
        reading.Text=w+" × "+h+"  ·  "+result;
    }
    async Task Measure()
    {
        if(measuring!=null){measuring.Cancel();return;}
        if(busy||game==null||game.Block!="")return;
        if(baseline==0)ResetReading();
        busy=true;
        foreach(UIElement c in body.Children)if(c!=bench)c.IsEnabled=false;
        foreach(UIElement c in bench.Children)if(c!=capture)c.IsEnabled=false;
        using var cancel=new CancellationTokenSource();
        measuring=cancel;
        capture.Content=Ui.Get("Capture.Cancel");
        instruction.Text=Ui.Get("Capture.Waiting");
        var step=baseline==0?CaptureStep.Baseline:CaptureStep.Engine;
        try
        {
            var progress=new Progress<string>(s=>{if(measuring==cancel)instruction.Text=Ui.Get("Capture."+s);});
            var fps=await Task.Run(()=>PresentCapture.Run(game.Exe,step,progress,cancel.Token));
            cancel.Token.ThrowIfCancellationRequested();
            if(step==CaptureStep.Baseline)
            {
                if(fps is <10 or >360)throw new CaptureFailure("OutsideRange");
                baseline=fps;instruction.Text=Ui.Get("Capture.Engine");return;
            }
            var sample=new FrameSample(baseline,fps,"1",null);
            if(!sample.Valid)throw new CaptureFailure("OutsideRange");
            Calibration.Read(AmdKey()).Save(sample);
            ResetReading();
            if(AmdProfile() is not {} profile){instruction.Text=Ui.Get("Reports.Unknown");return;}
            report=BenchmarkReport.From(profile,sample);
            share.Visibility=shareHelp.Visibility=Visibility.Visible;
            upload.IsEnabled=ReportService.Endpoint!=null;
            instruction.Text=upload.IsEnabled?"":Ui.Get("Reports.Disabled");
        }
        catch(CaptureFailure e){instruction.Text=Ui.Get("Capture."+e.Message);}
        catch(OperationCanceledException){instruction.Text=Ui.Get("Capture.Cancelled");}
        catch(Exception){instruction.Text=Ui.Get("Capture.StartFailed");}
        finally
        {
            busy=false;measuring=null;capture.Content=T("Run");
            foreach(UIElement c in body.Children)c.IsEnabled=true;
            foreach(UIElement c in bench.Children)c.IsEnabled=true;
            if(!install.IsVisible)install.IsEnabled=false;
        }
    }
}
