using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Dlss5Pilot;

internal enum CaptureCue { Start, Next, Saved, Retry }

public partial class MainWindow
{
    const int CaptureId=0x4538,HotkeyMessage=0x0312;
    const uint ControlShiftNoRepeat=0x4006,F8=0x77;
    const string CaptureShortcut="Ctrl+Shift+F8";
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint hwnd,int id);
    HwndSource? captureSource;
    bool registered,registrationFailed,closingCapture;

    void InitCaptureControls()
    {
        CaptureKey.Content=CText("Hotkey",CaptureShortcut);
        CaptureKey.Click+=(_,_)=>{registrationFailed=false;UpdateCapture();};
        SourceInitialized+=(_,_)=>{
            captureSource=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            captureSource?.AddHook(CaptureMessage);
            UpdateCapture();
        };
        Closed+=(_,_)=>{
            closingCapture=true;
            if(captureSource is {IsDisposed:false} source)
            {
                if(registered)UnregisterHotKey(source.Handle,CaptureId);
                source.RemoveHook(CaptureMessage);
            }
            captureSource=null;
            registered=false;
        };
    }

    void RefreshShortcut(bool eligible)
    {
        bool wanted=eligible&&(receipt==null||OwnProfile(receipt))&&SupportedGpu&&CaptureKey.IsChecked==true&&!closingCapture;
        if(!wanted)registrationFailed=false;
        if(captureSource is {IsDisposed:false} source)
        {
            if(wanted&&!registered&&!registrationFailed)
            {
                registered=RegisterHotKey(source.Handle,CaptureId,ControlShiftNoRepeat,F8);
                registrationFailed=!registered;
            }
            else if(!wanted&&registered)
            {
                UnregisterHotKey(source.Handle,CaptureId);
                registered=false;
            }
        }
        KeyWarning.Visibility=ShowIf(registrationFailed);
    }

    nint CaptureMessage(nint hwnd,int message,nint wParam,nint lParam,ref bool handled)
    {
        if(message!=HotkeyMessage||wParam!=CaptureId||!registered)return 0;
        handled=true;
        if(liveCapture==null&&!busy&&IsEnabled&&BenchButton.IsEnabled&&!Guide.IsVisible&&!Welcome.IsVisible&&
            game!=null&&PresentCapture.IsForeground(game.Exe))
            RunCapture(BenchButton,new RoutedEventArgs());
        return 0;
    }

    void Signal(CaptureCue cue)
    {
        if(closingCapture||CaptureAudio.IsChecked!=true||Testing.Scratch!=null)return;
        _=Task.Run(()=>{
            try
            {
                using var wave=new MemoryStream(CueWave(cue));
                using var player=new SoundPlayer(wave);
                player.PlaySync();
            }
            catch(Exception ex) when(ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or TimeoutException)
            { /* Audio is optional. Never interrupt a measurement for a missing device. */ }
        });
    }

    // Brief, faded mono pulses at a fixed low amplitude. Use the default playback device.
    internal static byte[] CueWave(CaptureCue cue)
    {
        const int rate=24000,gap=rate/14;
        int pulses=cue switch{CaptureCue.Next=>2,CaptureCue.Saved=>3,_=>1};
        int length=cue==CaptureCue.Retry?rate/3:rate/9;
        int hz=cue switch{CaptureCue.Start=>880,CaptureCue.Retry=>260,_=>1100};
        int bytes=2*(pulses*length+(pulses-1)*gap);
        using var stream=new MemoryStream();
        using var writer=new BinaryWriter(stream);
        writer.Write("RIFF"u8);writer.Write(bytes+36);writer.Write("WAVEfmt "u8);writer.Write(16);
        writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);
        writer.Write((short)2);writer.Write((short)16);writer.Write("data"u8);writer.Write(bytes);
        for(int p=0;p<pulses;p++)
        {
            if(p>0)writer.Write(new byte[gap*2]);
            for(int i=0;i<length;i++)
            {
                double fade=Math.Min(1,Math.Min(i,length-1-i)/180d);
                writer.Write((short)(6000*fade*Math.Sin(2*Math.PI*hz*i/rate)));
            }
        }
        return stream.ToArray();
    }
}
