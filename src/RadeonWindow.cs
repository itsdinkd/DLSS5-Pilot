using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dlss5Pilot;

// A separate window avoids constructing the RTX library, tour, engine tiles and generation controls.
internal sealed partial class RadeonWindow : Window
{
    readonly Compatibility db=new();
    readonly int family;
    readonly StackPanel body=new(){Margin=new Thickness(30)};
    readonly WrapPanel routes=new();
    readonly TextBlock title=Copy("",21),status=Copy(""),summary=Copy("");
    readonly TextBox preview=new(){IsReadOnly=true,Background=Paint("#101720"),Foreground=Paint("#CFD9E6"),
        BorderThickness=new Thickness(0),Padding=new Thickness(12),Height=166,TextWrapping=TextWrapping.Wrap,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Visibility=Visibility.Collapsed};
    readonly Button review=ActionButton("Review"),install=ActionButton("Confirm"),restore=ActionButton("Restore");
    readonly CheckBox trust=new(){Content=T("Trust"),Foreground=Brushes.White,Margin=new Thickness(0,12,0,12)};
    Game? game;
    Plan? plan;
    Api api;
    bool busy;
    string? managed;
    static string T(string key,params object[] args)=>Ui.Get("Radeon."+key,args);
    static SolidColorBrush Paint(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    static TextBlock Copy(string value,int size=14)=>new(){Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,
        Foreground=Paint("#CBD6E5"),Margin=new Thickness(0,5,0,8)};
    static Button ActionButton(string key)=>new(){Content=T(key),Margin=new Thickness(0,4,10,4),
        Foreground=Brushes.White,Background=Paint("#273849"),BorderThickness=new Thickness(0),Padding=new Thickness(15,9,15,9)};
    public RadeonWindow(GpuDevice gpu,string? start)
    {
        family=gpu.Rdna;
        Title=T("Title");Width=780;Height=790;MinWidth=540;MinHeight=500;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Paint("#111820");FontFamily=new FontFamily("Segoe UI");FontSize=14;
        MainWindow.Chrome(this);
        Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        body.Children.Add(Copy(T("Title"),26));
        var badge=Copy(gpu.Name+"  ·  "+T(family==4?"Supported":family==3?"Experimental":"Unsupported"));
        badge.Foreground=Paint("#7CE7C0");body.Children.Add(badge);
        body.Children.Add(Copy(T("Intro")));
        var choose=new WrapPanel();body.Children.Add(choose);
        var exe=ActionButton("Exe");choose.Children.Add(exe);
        exe.Click+=async(_,_)=>{var dlg=new OpenFileDialog{Filter="EXE|*.exe"};if(dlg.ShowDialog(this)==true)await Pick(dlg.FileName);};
        var folder=ActionButton("Folder");choose.Children.Add(folder);
        folder.Click+=async(_,_)=>{var dlg=new OpenFolderDialog();if(dlg.ShowDialog(this)==true)await Pick(dlg.FolderName);};
        body.Children.Add(title);body.Children.Add(routes);body.Children.Add(summary);
        body.Children.Add(review);body.Children.Add(preview);body.Children.Add(trust);body.Children.Add(install);
        status.Foreground=Paint("#FFC687");body.Children.Add(status);
        body.Children.Add(restore);
        review.Click+=async(_,_)=>await Work(Prepare);
        trust.Checked+=(_,_)=>install.IsEnabled=plan?.CanInstall==true;
        trust.Unchecked+=(_,_)=>install.IsEnabled=false;
        install.Click+=async(_,_)=>await Work(async()=>{
            if(plan?.CanInstall!=true||trust.IsChecked!=true)return;
            var pending=plan;
            Reset();status.Text=T("Working");
            var receipt=await Task.Run(()=>Install.Apply(pending));
            routes.Children.Clear();managed=receipt.Exe;restore.Visibility=Visibility.Visible;
            status.Text=T("Play");ShowBench(receipt);
        });
        restore.Click+=async(_,_)=>await Work(async()=>{
            if(managed==null)return;
            if(trust.IsChecked!=true||trust.Visibility!=Visibility.Visible)
            {
                trust.Content=T("RestoreTrust");trust.Visibility=Visibility.Visible;status.Text=T("RestoreHint");return;
            }
            string path=managed;
            Reset();await Task.Run(()=>Install.Restore(path));
            await LoadGame(path);status.Text=T("Restored");
        });
        Closing+=(_,e)=>e.Cancel=busy;
        AllowDrop=true;
        Drop+=async(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] { Length:1 } items)await Pick(items[0]);};
        InitBench(gpu.Name);
        db.Load();Reset();
        Loaded+=async(_,_)=>{if(start!=null)await Pick(start);};
    }
    void Reset()
    {
        bench.Visibility=Visibility.Collapsed;
        plan=null;trust.IsChecked=false;trust.Content=T("Trust");status.Text="";
        install.Visibility=preview.Visibility=trust.Visibility=review.Visibility=restore.Visibility=Visibility.Collapsed;
        install.IsEnabled=false;
    }
    async Task Work(Func<Task> job)
    {
        if(busy)return;
        busy=true;body.IsEnabled=false;
        try{await job();}
        catch(Exception e)
        {
            status.Text=e.Message;
            if(game!=null&&File.Exists(Install.RecordFile(game.Exe)))
            {managed=game.Exe;restore.Visibility=Visibility.Visible;review.Visibility=Visibility.Collapsed;}
            else if(game!=null&&Radeon.Supported(game,api,family))review.Visibility=Visibility.Visible;
        }
        finally{body.IsEnabled=true;busy=false;}
    }
    Task Pick(string path)=>Work(()=>LoadGame(path));
    async Task LoadGame(string path)
    {
        Reset();game=null;managed=null;routes.Children.Clear();summary.Text=title.Text="";
        var g=await Task.Run(()=>Scanner.Analyze(path,db));
        game=g;title.Text=g.Name+"  ·  "+(g.X64?"x64":"x86");
        if(Install.Read(g.Exe) is {} current)
        {
            managed=g.Exe;summary.Text=current.Exe;restore.Visibility=Visibility.Visible;
            status.Text=T("Managed");ShowBench(current);return;
        }
        if(g.Block.Length>0){status.Text=g.Block;return;}
        foreach(var a in new[]{Api.DX9,Api.DX10,Api.DX11,Api.DX12,Api.Vulkan})
        {
            var b=ActionButton("Api");b.Content=a;
            b.IsEnabled=Radeon.Supported(g,a,family);
            b.Click+=(_,_)=>SelectRoute(a);routes.Children.Add(b);
        }
        SelectRoute(g.Api);
    }
    void SelectRoute(Api selected)
    {
        Reset();api=selected;
        if(game==null||!Radeon.Supported(game,api,family)){summary.Text=T("Choose");return;}
        summary.Text=T("Route",api,api==Api.DX9?"DXVK + Vulkan":api==Api.Vulkan?"Vulkan":"DXGI");
        review.Visibility=Visibility.Visible;
    }
    async Task Prepare()
    {
        var g=game!;
        Reset();status.Text=T("Working");
        var ready=await Task.Run(Radeon.ModelsReady);
        string? source=null;
        if(!ready)
        {
            var dlg=new OpenFileDialog{Title=T("Source"),Filter="nvngx_dlssnr.dll|nvngx_dlssnr.dll"};
            if(dlg.ShowDialog(this)!=true){SelectRoute(api);return;}
            source=dlg.FileName;
        }
        plan=await Task.Run(async()=>{
            await Radeon.Download(g.X64);
            if(source!=null)Radeon.PrepareModels(g.X64,source);
            return Plan.ForRadeon(g,api,family);
        });
        preview.Text=g.Exe+"\n"+plan.Detail;
        preview.Visibility=Visibility.Visible;
        status.Text=plan.CanInstall?T("Ready",plan.Files.Count):T("Conflict");
        if(plan.CanInstall)trust.Visibility=install.Visibility=Visibility.Visible;
    }
}
