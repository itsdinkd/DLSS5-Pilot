using System.Runtime.InteropServices;

namespace Dlss5Pilot;

// Short, opt-in copy diagnostic. D3D11 and DXGI come from Windows, never the game folder.
internal static class RadeonCopy
{
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport("dxgi.dll")]
    static extern int CreateDXGIFactory(in Guid iid,out nint factory);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(nint adapter,int type,nint module,uint flags,nint levels,uint count,
        uint sdk,out nint device,out uint level,out nint context);

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct AdapterDesc
    {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
        public uint Vendor,Device,Subsystem,Revision;
        public nuint Video,System,Shared;
        public long Luid;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BufferDesc { public uint Size,Usage,Bind,Cpu,Misc,Stride; }
    [StructLayout(LayoutKind.Sequential)]
    struct QueryDesc { public uint Type,Misc; }

    // Slots from IDXGIFactory, IDXGIAdapter, ID3D11Device and ID3D11DeviceContext in the Windows SDK.
    static T Method<T>(nint instance,int slot) where T:Delegate=>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size));
    delegate int EnumAdapters(nint factory,uint index,out nint adapter);
    delegate int GetDesc(nint adapter,out AdapterDesc desc);
    delegate int CreateBuffer(nint device,in BufferDesc desc,nint initial,out nint buffer);
    delegate int CreateQuery(nint device,in QueryDesc desc,out nint query);
    delegate void CopyResource(nint context,nint dest,nint source);
    delegate void End(nint context,nint query);
    delegate int GetData(nint context,nint query,out int ready,uint size,uint flags);
    delegate void Flush(nint context);

    static void Check(int hr){if(hr<0)throw new InvalidOperationException();}
    internal static double Measure(string gpu)
    {
        Check(CreateDXGIFactory(new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369"),out var factory));
        try
        {
            var enumerate=Method<EnumAdapters>(factory,7);
            for(uint i=0;enumerate(factory,i,out var adapter)==0;i++)
            {
                try
                {
                    Check(Method<GetDesc>(adapter,8)(adapter,out var desc));
                    if(desc.Vendor==0x1002&&string.Equals(desc.Name.Trim(),gpu.Trim(),StringComparison.OrdinalIgnoreCase))
                        return MeasureAdapter(adapter);
                }
                finally{Marshal.Release(adapter);}
            }
            return 0;
        }
        finally{Marshal.Release(factory);}
    }
    static double MeasureAdapter(nint adapter)
    {
        const int bytes=16<<20,copies=24;
        Check(D3D11CreateDevice(adapter,0,0,0,0,0,7,out var device,out _,out var context));
        nint a=0,b=0,query=0;
        try
        {
            var create=Method<CreateBuffer>(device,3);
            var buffer=new BufferDesc{Size=bytes};
            Check(create(device,buffer,0,out a));
            Check(create(device,buffer,0,out b));
            Check(Method<CreateQuery>(device,24)(device,new QueryDesc(),out query)); // D3D11_QUERY_EVENT
            var copy=Method<CopyResource>(context,47);
            var end=Method<End>(context,28);
            var flush=Method<Flush>(context,111);
            var read=Method<GetData>(context,29);
            var watch=new Stopwatch();
            void Batch(int count)
            {
                watch.Restart();
                for(int i=0;i<count;i++)copy(context,i%2==0?b:a,i%2==0?a:b);
                end(context,query);
                flush(context);
                while(true)
                {
                    int hr=read(context,query,out int done,4,1);
                    Check(hr);
                    if(hr==0&&done!=0)break;
                    if(watch.ElapsedMilliseconds>3000)throw new InvalidOperationException();
                    Thread.Yield();
                }
                watch.Stop();
            }
            Batch(2);
            Batch(copies);
            return copies*(double)bytes/watch.Elapsed.TotalSeconds/1e9;
        }
        finally
        {
            if(query!=0)Marshal.Release(query);
            if(b!=0)Marshal.Release(b);
            if(a!=0)Marshal.Release(a);
            Marshal.Release(context);Marshal.Release(device);
        }
    }
}
