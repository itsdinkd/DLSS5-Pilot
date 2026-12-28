using System.Windows;

namespace Dlss5Pilot;

public partial class MainWindow
{
    Calibration? calibration;
    string? profileKey;
    string generationKey="";
    bool restoring,usingSamples,confirmClear,readFailed;

    void ToggleCalibration(object sender,RoutedEventArgs e)
    {
        bool open=CalibrationBox.Visibility!=Visibility.Visible;
        CalibrationBox.Visibility=ShowIf(open);
        if(open){CalibrationBox.UpdateLayout();CalibrationBox.BringIntoView();SampleBase.Focus();}
    }
    void ResetSampleForm()
    {
        ResetCapture();
        SampleBase.Clear();SampleEngine.Clear();SampleOutput.Clear();
        SampleMessage.Text="";
        confirmClear=false;ClearProfile.Content=P("Clear");
    }
    void RestoreSample()
    {
        restoring=true;
        try
        {
            usingSamples=calibration?.Samples.Length>0;
            MeasuredCost.Value=0;
            BaseRate.Value=usingSamples?calibration!.Baseline:90;
            example=!usingSamples;
        }
        finally{restoring=false;}
    }
    static bool DataError(Exception e)=>e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or System.Security.SecurityException;

    void SyncProfile(int w,int h,int passes,int factor)
    {
        string extra=Current switch{
            Engine.OptiScaler=>$"{passes}|{(int)Scale.Value}|{(int)Strength.Value}|{PreSr.IsChecked}",
            Engine.Turkey=>$"{(int)Stage.Value}",
            Engine.Lecram=>$"{UseBridge.IsChecked}",
            Engine.Chicken=>$"{lib.Dfc7}",
            _=>""};
        var key=game==null||IsRadeon&&!RadeonEligible?null:Calibration.Identity(game,Current,SelectedApi,CardName,w,h,
            IsRadeon?RadeonSelection.Profile:$"{extra}|{Dlss.IsChecked}|{Hdr.IsChecked}|{hsfFactors}|{FrameWarp.IsChecked}");
        string gen=IsRadeon?factor.ToString(CultureInfo.InvariantCulture):$"{factor}|{NativeFg.IsChecked}|{plan?.S.NativeFg}|{(paidSelected&&game!=null&&UnlockChoice.For(game,SelectedApi).Dash)}";
        if(key!=profileKey)
        {
            bool reset=usingSamples||scenarioGame!=game?.Exe;
            profileKey=key;calibration=null;readFailed=false;
            try{if(key!=null)calibration=Calibration.Read(key);}
            catch(Exception e) when(DataError(e)){readFailed=true;}
            if(reset||calibration?.Samples.Length>0)RestoreSample();
            else {restoring=true;MeasuredCost.Value=0;restoring=false;}
            ResetSampleForm();
        }
        if(gen!=generationKey){generationKey=gen;ResetSampleForm();}
        CalibrateButton.IsEnabled=calibration!=null;
        if(calibration==null)CalibrationBox.Visibility=Visibility.Collapsed;
        ProfileStatus.Text=readFailed?P("ReadError"):game==null?P("NeedGame"):
            calibration?.Samples.Length>0?P(usingSamples?"Count":"Paused",calibration.Samples.Length):P("NoSamples");
        ClearProfile.IsEnabled=calibration?.Samples.Length>0;
        ProfileName.Text=P("Profile",game?.Name??"",HelpEngine.Text,SelectedApi,w,h);
        SampleEngineBox.Visibility=ShowIf(passes>0);
        SampleOutputBox.Visibility=ShowIf(factor>1);
        OutputHint.Text=P("OutputField",factor);
        SampleHint.Text=P(passes>0?"Record":"RecordHsf")+(factor>1?" "+P("RecordOutput"):"");
        UpdateCapture();
    }

    static bool ReadRate(string text,out double value)=>
        double.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.CurrentCulture,out value)||
        double.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value);
    void SaveSample(object sender,RoutedEventArgs e)
    {
        if(calibration==null)return;
        ReadRate(SampleBase.Text.Trim(),out double baseline);
        ReadRate(SampleEngine.Text.Trim(),out double rendered);
        ReadRate(SampleOutput.Text.Trim(),out double output);
        bool hsf=Current==Engine.HsfOnly;
        bool include=SampleOutputBox.Visibility==Visibility.Visible&&!string.IsNullOrWhiteSpace(SampleOutput.Text);
        var sample=new FrameSample(baseline,hsf?baseline:rendered,generationKey,include?output:null);
        if(!sample.Valid||hsf&&!include){SampleMessage.Text=P(hsf?"InvalidHsf":"Invalid");return;}
        StoreSample(sample);
    }
    void ClearSamples(object sender,RoutedEventArgs e)
    {
        if(!confirmClear){confirmClear=true;ClearProfile.Content=P("ConfirmClear");return;}
        StoreSample(null);
    }
    void StoreSample(FrameSample? sample)
    {
        try
        {
            calibration=calibration!.Save(sample);
            ResetSampleForm();RestoreSample();RenderPerformance();
            SampleMessage.Text=P(sample==null?"Cleared":"Saved");
        }
        catch(Exception ex) when(DataError(ex)){SampleMessage.Text=P("WriteError");}
    }
    void ResumeProfile(object sender,RoutedEventArgs e)
    {
        RestoreSample();RenderPerformance();
    }
}
