using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace Dlss5Pilot;

internal readonly record struct FrameEstimate(double Average,double Low,double High,double Output)
{
    public static FrameEstimate For(double fps,double cost,int passes,int multiplier)
    {
        double Rate(double weight)=>1000/(1000/fps+weight*passes*cost);
        return new(Rate(1),Rate(1.6),Rate(.6),Rate(1)*multiplier);
    }

    public int Suggest(int target,bool two,bool multi,int max)
    {
        if(Average<55||Average>=target)return 1;
        if(two&&Average*2>=target)return 2;
        if(multi)
            for(int i=3;i<=max;i++)if(Average*i>=target||i==max)return i;
        return two?2:1;
    }
}

internal record Hardware(string Cpu,int Threads,double Total,double Free)
{
    [StructLayout(LayoutKind.Sequential)]
    struct Memory { public uint Size,Load; public ulong Total,Free,Page,AvailablePage,Virtual,AvailableVirtual,Extended; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory memory);

    public static Hardware Read()
    {
        string name="";
        try { using var key=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
              name=(key?.GetValue("ProcessorNameString") as string)?.Trim()??""; }
        catch(Exception e) when(e is UnauthorizedAccessException or IOException or System.Security.SecurityException){}
        Memory m=new(){Size=(uint)Marshal.SizeOf<Memory>()};
        if(!GlobalMemoryStatusEx(ref m))m=default;
        return new(name,Environment.ProcessorCount,m.Total/1073741824d,m.Free/1073741824d);
    }
    public bool Pressure=>Total>0&&Free<Math.Min(2,Total*.05);
}

internal record Probe(double CpuMs,double RamGBs,double GpuGBs,double RelativeCost)
{
    public static Probe Run(string gpu,bool radeon=false)
    {
        const int size=16<<20;
        byte[] a=new byte[size],b=new byte[size];
        Array.Fill(a,(byte)111);
        Array.Copy(a,b,size);
        var watch=Stopwatch.StartNew();
        for(int i=0;i<24;i++)Array.Copy(a,b,size);
        double ram=24d*size/watch.Elapsed.TotalSeconds/1e9;
        watch.Restart();
        double sum=0;
        for(int i=1;i<=4000000;i++)sum+=Math.Sqrt(i);
        double cpu=watch.Elapsed.TotalMilliseconds;
        GC.KeepAlive(sum);
        try
        {
            if(radeon)return new(cpu,ram,RadeonCopy.Measure(gpu),1);
            var (speed,ratio)=CudaCopy.Measure(gpu);
            return new(cpu,ram,speed,ratio);
        }
        catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or InvalidOperationException)
        { return new(cpu,ram,0,1); }
    }
}

// Only reached via the opt-in benchmark. No game, add-on or NGX runtime is loaded.
internal static class CudaCopy
{
    const string Driver="nvcuda.dll";
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuInit(uint flags);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuDeviceGetCount(out int count);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuDeviceGetName([Out] byte[] name,int size,int device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuDeviceGetAttribute(out int value,int attribute,int device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuDevicePrimaryCtxRetain(out IntPtr context,int device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuDevicePrimaryCtxRelease_v2(int device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuCtxPushCurrent_v2(IntPtr context);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuCtxPopCurrent_v2(out IntPtr context);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuMemAlloc_v2(out ulong address,nuint size);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuMemFree_v2(ulong address);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuMemsetD8_v2(ulong address,byte value,nuint size);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuMemcpyDtoD_v2(ulong dest,ulong source,nuint size);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Driver)] static extern int cuCtxSynchronize();
    static void Check(int status){if(status!=0)throw new InvalidOperationException();}
    public static (double,double) Measure(string gpu)
    {
        Check(cuInit(0));
        Check(cuDeviceGetCount(out int count));
        for(int device=0;device<count;device++)
        {
            byte[] name=new byte[256];
            Check(cuDeviceGetName(name,name.Length,device));
            if(Encoding.UTF8.GetString(name).TrimEnd('\0').Replace("NVIDIA GeForce ","")!=gpu)continue;
            Check(cuDeviceGetAttribute(out int sms,16,device));
            Check(cuDeviceGetAttribute(out int khz,13,device));
            if(sms<=0||khz<=0)break;
            Check(cuDevicePrimaryCtxRetain(out var ctx,device));
            try
            {
                Check(cuCtxPushCurrent_v2(ctx));
                ulong a=0,b=0;
                try
                {
                    const int bytes=32<<20;
                    Check(cuMemAlloc_v2(out a,bytes));
                    Check(cuMemAlloc_v2(out b,bytes));
                    Check(cuMemsetD8_v2(a,7,bytes));
                    Check(cuMemcpyDtoD_v2(b,a,bytes));
                    Check(cuCtxSynchronize());
                    var timer=Stopwatch.StartNew();
                    for(int i=0;i<32;i++)Check(cuMemcpyDtoD_v2(b,a,bytes));
                    Check(cuCtxSynchronize());
                    double speed=32d*bytes/timer.Elapsed.TotalSeconds/1e9;
                    return (speed,128d*2520000/sms/khz);
                }
                finally
                {
                    if(b!=0)cuMemFree_v2(b);
                    if(a!=0)cuMemFree_v2(a);
                    cuCtxPopCurrent_v2(out _);
                }
            }
            finally { cuDevicePrimaryCtxRelease_v2(device); }
        }
        throw new InvalidOperationException();
    }
}
