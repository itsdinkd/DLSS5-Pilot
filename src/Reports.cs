using System.Windows;

namespace Dlss5Pilot;

// This DTO is the entire wire format. Never serialize Game, Hardware, Settings, Calibration or a receipt.
internal record ReportProfile(string Game,string Gpu,string Cpu,int Threads,int Ram,int Engine,int Api,
    int Width,int Height,int Passes,int Scale,int Strength,int Flags,int Factor,int Stage,int OS=0)
{
    static readonly Dictionary<string,string> known=ReadCatalog();
    static Dictionary<string,string> ReadCatalog()
    {
        using var file=typeof(ReportProfile).Assembly.GetManifestResourceStream("Pilot.games.json")!;
        return new(JsonSerializer.Deserialize<Dictionary<string,string>>(file)!,StringComparer.OrdinalIgnoreCase);
    }
    internal static ReportProfile? Create(Game game,string gpu,Hardware hw,Engine engine,Api api,int width,int height,
        int passes,int scale,int strength,int flags,int factor,int stage)
    {
        if(game.Block!=""||api==Dlss5Pilot.Api.Unknown||!known.TryGetValue(game.FileName,out var slug))return null;
        var model=Regex.Match(gpu,@"\bRTX\s*((?:20|30|40|50)\d\d)\b(\s+Ti)?(\s+SUPER)?(\s+Laptop)?",RegexOptions.IgnoreCase);
        string card;
        if(model.Success)
            card="RTX"+model.Groups[1].Value+(model.Groups[2].Success?"Ti":"")+
                (model.Groups[3].Success?"Super":"")+(model.Groups[4].Success?"Mobile":"");
        else if(engine==Dlss5Pilot.Engine.Amd && Regex.Match(gpu,@"\bRX\s*([79]\d{3})(?!\d)(\s*XTX|\s*XT)?",RegexOptions.IgnoreCase) is {Success:true} rx)
            card="RX"+rx.Groups[1].Value+rx.Groups[2].Value.Trim().ToUpperInvariant();
        else return null;
        var cpu=Regex.Match(hw.Cpu,@"\b(?:Ryzen\s+([3579])|Core(?:\(TM\))?\s+(?:i|Ultra\s+)([3579]))",RegexOptions.IgnoreCase);
        var tier=!cpu.Success?"Other":cpu.Groups[1].Success?"Ryzen"+cpu.Groups[1].Value:"Core"+cpu.Groups[2].Value;
        static int Bucket(double n)=>n<=0?0:n<=4?4:n<=8?8:n<=16?16:n<=32?32:n<=64?64:128;
        return new(slug,card,tier,Bucket(hw.Threads),Bucket(Math.Round(hw.Total)),(int)engine,(int)api,
            width,height,passes,scale,strength,flags,factor,stage,
            OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)?11:OperatingSystem.IsWindowsVersionAtLeast(10)?10:0);
    }
}
internal record BenchmarkReport(ReportProfile Profile,int Base,int Rendered,int Output)
{
    internal static BenchmarkReport From(ReportProfile profile,FrameSample s)=>
        new(profile,(int)Math.Round(s.Base),(int)Math.Round(s.Rendered),(int)Math.Round(s.Output??0));
}
internal record CommunityEstimate(ReportProfile Profile,int Base,int Rendered,int Output,int Count)
{
    internal bool Valid=>Profile!=null&&Count>=3&&Base is >=10 and <=360&&Rendered is >=1 and <=1000&&Output is >=0 and <=3000;
}
internal static class ReportService
{
    static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
        {Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=2*1024*1024};
    static readonly JsonSerializerOptions wire=new(){PropertyNamingPolicy=null};
    internal static readonly Uri? Endpoint=ReadEndpoint();
    static Uri? ReadEndpoint()
    {
        // A single public origin serves validated reports and anonymous aggregate estimates.
        var origin=typeof(ReportService).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute),false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key=="PilotReportOrigin")?.Value;
        return Uri.TryCreate(origin,UriKind.Absolute,out var url)&&url.Scheme=="https"&&url.UserInfo==""&&url.PathAndQuery=="/"&&url.Fragment==""?url:null;
    }
    sealed record ReportAck(int id);
    internal static async Task<int> Submit(BenchmarkReport sample)
    {
        using var payload=new StringContent(JsonSerializer.Serialize(sample,wire),Encoding.UTF8,"application/json");
        using var result=await client.PostAsync(new Uri(Endpoint!,"v1/reports"),payload);
        if(result.StatusCode!=System.Net.HttpStatusCode.Created&&result.StatusCode!=System.Net.HttpStatusCode.OK)
            throw new InvalidDataException();
        var acknowledgement=JsonSerializer.Deserialize<ReportAck>(await result.Content.ReadAsStringAsync());
        if(acknowledgement is not {id:>0})throw new InvalidDataException();
        return acknowledgement.id;
    }
    internal static async Task<CommunityEstimate[]> Read()
    {
        var bytes=await client.GetByteArrayAsync(new Uri(Endpoint!,"v1/estimates"));
        var summaries=JsonSerializer.Deserialize<CommunityEstimate[]>(bytes)??[];
        return summaries.Where(x=>x is {Valid:true}).Take(6000).ToArray();
    }
}
public partial class MainWindow
{
    BenchmarkReport? pending;
    ReportProfile? profile;
    CommunityEstimate[] community=[];
    bool uploading;
    static string R(string id,params object[] args)=>Ui.Get("Reports."+id,args);
    void InitReports()
    {
        BrowseReportsButton.Visibility=ShowIf(ReportService.Endpoint!=null);
        if(ReportService.Endpoint==null||Testing.Scratch!=null)return;
        Loaded+=async(_,_)=>{
            try{community=await ReportService.Read();RenderPerformance();}
            catch(Exception){CommunityStatus.Text=R("Offline");}
        };
    }
    ReportProfile? MatchProfile(int w,int h,int passes,int factor)
    {
        if(game==null)return null;
        if(IsRadeon)
        {
            if(!RadeonEligible)return null;
            int options=(ClassicMode.IsChecked==true?1:0)|(SilverModel.IsChecked==true?2:0)|
                (game.X64?256:0)|(game.XboxPackage!=null?512:0);
            return ReportProfile.Create(game,CardName,hardware,Engine.Amd,SelectedApi,w,h,passes,
                (int)Scale.Value,(int)Strength.Value,options,factor,0);
        }
        int flags=(Dlss.IsChecked==true?1:0)|(plan?.S.NativeFg==true||NativeFg.IsChecked==true?2:0)|
            (hsfFactors?4:0)|(FrameWarp.IsChecked==true?8:0)|(UseBridge.IsChecked==true?16:0)|
            (PreSr.IsChecked==true&&Current==Engine.OptiScaler?32:0)|(Hdr.IsChecked==true?64:0)|
            (paidSelected&&UnlockChoice.For(game,SelectedApi).Dash?128:0)|(game.X64?256:0)|
            (game.XboxPackage!=null?512:0)|(MFG.IsChecked==true?1024:0);
        return ReportProfile.Create(game,CardName,hardware,Current,SelectedApi,w,h,passes,
            Current==Engine.OptiScaler?(int)Scale.Value:100,Current==Engine.OptiScaler?(int)Strength.Value:0,
            flags,factor,Current==Engine.Turkey?(int)Stage.Value:0);
    }
    void ReportReady(FrameSample? sample)
    {
        pending=sample!=null&&profile!=null?BenchmarkReport.From(profile,sample):null;
        SharePanel.Visibility=ShowIf(sample!=null);
        UploadReport.IsEnabled=pending!=null&&!uploading&&ReportService.Endpoint!=null;
        ExportReport.IsEnabled=pending!=null;
        UploadStatus.Text=pending==null?R("Unknown"):ReportService.Endpoint==null?R("Disabled"):"";
    }
    void ExportRun(object sender,RoutedEventArgs e)
    {
        if(pending is not {} report)return;
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter="JSON|*.json",FileName="pilot-benchmark.json"};
        if(dialog.ShowDialog(this)!=true)return;
        try{Local.Save(dialog.FileName,JsonSerializer.Serialize(report,Local.Json));}
        catch(Exception){UploadStatus.Text=P("WriteError");}
    }
    void BrowseReports(object sender,RoutedEventArgs e)
    {
        if(ReportService.Endpoint==null)return;
        try{Process.Start(new ProcessStartInfo(ReportService.Endpoint.AbsoluteUri){UseShellExecute=true});}
        catch(Exception ex){Error(ex);}
    }
    async void UploadRun(object sender,RoutedEventArgs e)
    {
        if(uploading||pending is not {} report||ReportService.Endpoint==null)return;
        if(!Dialog(R("ConfirmTitle"),R("ConfirmBody")+"\n\n"+JsonSerializer.Serialize(report,Local.Json),R("Publish")))return;
        uploading=true;UploadReport.IsEnabled=false;UploadStatus.Text=R("Sending");
        try
        {
            int id=await ReportService.Submit(report);
            if(ReferenceEquals(pending,report))UploadStatus.Text=R("Sent",id);
        }
        catch(Exception)
        {
            if(ReferenceEquals(pending,report)){UploadStatus.Text=R("Failed");UploadReport.IsEnabled=true;}
        }
        finally{uploading=false;if(pending!=null&&!ReferenceEquals(pending,report))UploadReport.IsEnabled=true;}
    }
}
