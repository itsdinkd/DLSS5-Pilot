using System.IO.Compression;

namespace Dlss5Pilot;

internal static class RuntimePack
{
    internal const string Official="Runtimes/Pilot/RTX50/nvngx_dlssnr.dll";
    internal const string Community="Runtimes/Pilot/RTX20-40/nvngx_dlssnr.dll";

    // The private build embeds only verified release files. Never update a game or replace a local file here.
    internal static void Prepare(int series,string root)
    {
        if(series is not (20 or 30 or 40 or 50))return;
        Directory.CreateDirectory(root);
        using var resource=typeof(RuntimePack).Assembly.GetManifestResourceStream("Pilot.runtime.zip");
        if(resource==null)return;
        using var archive=new ZipArchive(resource,ZipArchiveMode.Read);
        foreach(var entry in archive.Entries)
        {
            if(entry.FullName==(series==50?Community:Official))continue;
            var destination=Local.In(root,entry.FullName);
            if(File.Exists(destination))continue;
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            var tmp=destination+"."+Guid.NewGuid().ToString("N")+".part";
            try
            {
                entry.ExtractToFile(tmp,false);
                if(new FileInfo(tmp).Length!=entry.Length)throw new InvalidDataException(entry.FullName);
                File.Move(tmp,destination,false);
            }
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
