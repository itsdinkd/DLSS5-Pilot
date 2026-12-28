using System.Runtime.InteropServices;
using System.ComponentModel;

namespace Dlss5Pilot;

internal enum CaptureStep { Baseline, Engine, Output }
internal class CaptureFailure(string reason):Exception(reason);

internal static class PresentCapture
{
    internal const string Digest="809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A";
    const int Seconds=20;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder name,ref int size);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    internal static bool IsForeground(string exe)=>Matches(Foreground(),exe);
    static int Foreground()
    {
        GetWindowThreadProcessId(GetForegroundWindow(),out int pid);
        return pid;
    }
    static bool Matches(int pid,string exe)
    {
        if(pid<=0)return false;
        var handle=OpenProcess(0x1000,false,pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if(handle==IntPtr.Zero)return false;
        try
        {
            int size=32768;
            var path=new StringBuilder(size);
            return QueryFullProcessImageName(handle,0,path,ref size)&&
                string.Equals(path.ToString(),Path.GetFullPath(exe),StringComparison.OrdinalIgnoreCase);
        }
        finally{CloseHandle(handle);}
    }

    public static async Task<double> Run(string exe,CaptureStep step,IProgress<string> status,CancellationToken cancel)
    {
        string tool=Local.In(Local.Lib,"PresentMon/PresentMon-2.6.1-x64.exe");
        if(!File.Exists(tool))throw new CaptureFailure("MissingTool");
        using var file=File.OpenRead(tool);
        if(Convert.ToHexString(await SHA256.HashDataAsync(file,cancel))!=Digest)throw new CaptureFailure("InvalidTool");
        var clock=Stopwatch.StartNew();
        int pid;
        while(!Matches(pid=Foreground(),exe))
        {
            if(clock.Elapsed.TotalSeconds>=60)throw new CaptureFailure("NoFocus");
            await Task.Delay(250,cancel);
        }
        status.Report("Settling");
        await Task.Delay(3000,cancel);
        if(Foreground()!=pid||!Matches(pid,exe))throw new CaptureFailure("LostFocus");
        cancel.ThrowIfCancellationRequested();
        string session="Pilot"+Guid.NewGuid().ToString("N");
        var start=new ProcessStartInfo(tool)
        {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            WorkingDirectory=Environment.SystemDirectory,
            Arguments=$"--process_id {pid} --session_name {session} --timed {Seconds} --terminate_after_timed --terminate_on_proc_exit --no_track_input --output_stdout --no_console_stats --track_frame_type"
        };
        using var proc=Process.Start(start)??throw new CaptureFailure("StartFailed");
        status.Report("Recording");
        var csv=proc.StandardOutput.ReadToEndAsync();
        var error=proc.StandardError.ReadToEndAsync();
        clock.Restart();
        try
        {
            while(!proc.HasExited)
            {
                cancel.ThrowIfCancellationRequested();
                if(clock.Elapsed.TotalSeconds>30)throw new CaptureFailure("Timeout");
                if(Foreground()!=pid)throw new CaptureFailure("LostFocus");
                await Task.Delay(150,cancel);
            }
            string stderr=await error;
            if(stderr.Contains("access denied",StringComparison.OrdinalIgnoreCase))throw new CaptureFailure("Denied");
            if(proc.ExitCode!=0)throw new CaptureFailure("StartFailed");
            cancel.ThrowIfCancellationRequested();
            return Parse(await csv,pid,step);
        }
        finally
        {
            if(!proc.HasExited)
            {
                // Stop only our uniquely named trace. The timed process also exits independently.
                try
                {
                    start.Arguments=$"--session_name {session} --terminate_existing_session";
                    start.RedirectStandardOutput=start.RedirectStandardError=false;
                    using var stop=Process.Start(start);
                    if(stop!=null)await stop.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
                }
                catch(Exception e) when(e is Win32Exception or TimeoutException or InvalidOperationException){}
            }
        }
    }

    sealed class Chain
    {
        public int Count;
        public double First,Last,DisplayMs;
        public bool Generated;
    }
    static bool Number(string text,out double value)=>double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value)&&double.IsFinite(value);

    internal static double Parse(string csv,int pid,CaptureStep step)
    {
        using var input=new StringReader(csv);
        var chains=new Dictionary<string,Chain>();
        int id=-1,swap=-1,time=-1,display=-1,type=-1,columns=0;
        bool output=step==CaptureStep.Output;
        while(input.ReadLine() is string line)
        {
            if(string.IsNullOrWhiteSpace(line))continue;
            var cells=line.Split(',');
            if(columns==0)
            {
                if(cells[0]!="Application")continue;
                columns=cells.Length;
                id=Array.IndexOf(cells,"ProcessID");swap=Array.IndexOf(cells,"SwapChainAddress");
                time=Array.IndexOf(cells,"TimeInMs");display=Array.IndexOf(cells,"MsBetweenDisplayChange");
                type=Array.IndexOf(cells,"FrameType");
                if(id<0||swap<0||time<0||display<0||type<0)throw new CaptureFailure("BadCsv");
                continue;
            }
            // The executable name may contain commas. All remaining columns are fixed.
            int offset=cells.Length-columns;
            if(offset<0||!int.TryParse(cells[id+offset],out int actual)||actual!=pid||
               !Number(cells[time+offset],out var ms)||ms<0)continue;
            string key=cells[swap+offset];
            if(!chains.TryGetValue(key,out var chain))chains[key]=chain=new();
            double interval=0;
            if(output&&(!Number(cells[display+offset],out interval)||interval<=0))continue;
            if(chain.Count==0)chain.First=ms;
            else if(output)chain.DisplayMs+=interval;
            chain.Last=ms;
            chain.Count++;
            if(cells[type+offset] is not ("Application" or "NotSet" or "Unspecified" or "NA" or "Unknown"))
                chain.Generated=true;
        }
        var main=chains.Values.OrderByDescending(c=>c.Count).FirstOrDefault();
        if(main==null||main.Count<30||main.Last-main.First<16000)throw new CaptureFailure("TooShort");
        if(!output&&main.Generated)throw new CaptureFailure("DisableFg");
        double duration=output?main.DisplayMs:main.Last-main.First;
        if(duration<16000||duration>22000)throw new CaptureFailure("TooShort");
        double fps=(main.Count-1)*1000d/duration;
        if(fps<(step==CaptureStep.Baseline?10:1)||fps>(step==CaptureStep.Baseline?360:output?3000:1000))
            throw new CaptureFailure("OutsideRange");
        return fps;
    }
}
