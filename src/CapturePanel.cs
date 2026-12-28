using System.Windows;

namespace Dlss5Pilot;

public partial class MainWindow
{
    CancellationTokenSource? liveCapture;
    CaptureStep nextCapture;
    double capturedBase,capturedEngine;
    static string CText(string id,params object[] values)=>Ui.Get("Capture."+id,values);

    void InitCapture()
    {
        InitCaptureControls();
        Closed+=(_,_)=>liveCapture?.Cancel();
    }

    void ResetCapture()
    {
        ReportReady(null);
        liveCapture?.Cancel();
        nextCapture=CaptureStep.Baseline;
        capturedBase=capturedEngine=0;
        CaptureStatus.Text="";
    }

    void UpdateCapture()
    {
        bool active=liveCapture!=null;
        bool allowed=(!IsRadeon||RadeonEligible)&&game!=null&&game.Block==""&&SelectedApi!=Api.Unknown&&calibration!=null&&
            !(Current==Engine.HsfOnly&&SampleOutputBox.Visibility!=Visibility.Visible);
        BenchButton.IsEnabled=active||allowed&&!probeBusy;
        RefreshShortcut(allowed);
        BenchButton.Content=active?CText("Cancel"):P("Run");
        BenchButton.ToolTip=CText(active?"CancelHint":"Tooltip");
        CapturePrompt.Text=game==null?CText("SelectGame"):!allowed?CText("Unavailable"):
            nextCapture==CaptureStep.Output?CText("Output",MultiplierForCapture):
            CText(nextCapture==CaptureStep.Baseline?"Baseline":"Engine");
        ProbeButton.IsEnabled=SupportedGpu&&!active&&!probeBusy;
        SaveRun.IsEnabled=!active;
        SampleBase.IsReadOnly=SampleEngine.IsReadOnly=SampleOutput.IsReadOnly=active;
        ClearProfile.IsEnabled=!active&&calibration?.Samples.Length>0;
        RestartCapture.Visibility=ShowIf(!active&&nextCapture!=CaptureStep.Baseline);
    }
    int MultiplierForCapture=>IsRadeon?RadeonMultiplier:MFG.IsChecked==true?Multiplier:2;

    void RestartMeasurement(object sender,RoutedEventArgs e)
    {
        ResetSampleForm();UpdateCapture();
    }

    async void RunCapture(object sender,RoutedEventArgs e)
    {
        if(liveCapture!=null){liveCapture.Cancel();return;}
        if(game==null||!BenchButton.IsEnabled||game.Block!=""||calibration==null)return;
        var profile=profileKey;
        var gen=generationKey;
        var step=nextCapture;
        string path=game.Exe;
        using var token=new CancellationTokenSource();
        liveCapture=token;
        UpdateCapture();
        CaptureStatus.Text=CText("Waiting");
        var progress=new Progress<string>(key=>{
            if(liveCapture!=token||token.IsCancellationRequested)return;
            CaptureStatus.Text=CText(key);
            if(key=="Recording")Signal(CaptureCue.Start);
        });
        var finish=CaptureCue.Retry;
        try
        {
            double rate=await Task.Run(()=>PresentCapture.Run(path,step,progress,token.Token));
            token.Token.ThrowIfCancellationRequested();
            if(profile!=profileKey||gen!=generationKey)return;
            finish=AcceptReading(step,rate);
        }
        catch(OperationCanceledException){CaptureStatus.Text=CText("Cancelled");}
        catch(CaptureFailure failure){CaptureStatus.Text=CText(failure.Message);}
        catch(Exception ex) when(DataError(ex)||ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {CaptureStatus.Text=CText("StartFailed");}
        finally{liveCapture=null;UpdateCapture();Signal(finish);}
    }

    internal CaptureCue AcceptReading(CaptureStep step,double fps)
    {
        string value=fps.ToString("0.##");
        if(step==CaptureStep.Baseline)
        {
            ResetSampleForm();
            capturedBase=fps;
            SampleBase.Text=value;
            nextCapture=Current==Engine.HsfOnly?CaptureStep.Output:CaptureStep.Engine;
            CaptureStatus.Text=CText("Recorded",value);
            return CaptureCue.Next;
        }
        if(step==CaptureStep.Engine)
        {
            capturedEngine=fps;
            SampleEngine.Text=value;
            if(SampleOutputBox.Visibility==Visibility.Visible)
            {
                nextCapture=CaptureStep.Output;
                CaptureStatus.Text=CText("Recorded",value);
                return CaptureCue.Next;
            }
        }
        else SampleOutput.Text=value;
        double rendered=Current==Engine.HsfOnly?capturedBase:capturedEngine;
        var sample=new FrameSample(capturedBase,rendered,generationKey,step==CaptureStep.Output?fps:null);
        if(!sample.Valid){CaptureStatus.Text=CText("OutsideRange");return CaptureCue.Retry;}
        StoreSample(sample);
        if(nextCapture==CaptureStep.Baseline)ReportReady(sample);
        CaptureStatus.Text=nextCapture==CaptureStep.Baseline?CText("Saved",value):P("WriteError");
        return nextCapture==CaptureStep.Baseline?CaptureCue.Saved:CaptureCue.Retry;
    }
}
