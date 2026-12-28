using System.Windows;
using System.Windows.Controls;

namespace Dlss5Pilot;

enum Route { Direct, Helper, Experimental, Unsupported }

static class Routes
{
    // Keep evidence and badge together. Only an engine's documented helper
    // qualifies. A generic wrapper or a different engine build is experimental.
    internal static (Route Badge,string? Reason) For(Engine engine,Api api,bool? x64=null,
        bool? nativeDlss=null,bool chicken7=true,bool bridge=false)
    {
        if(api==Api.Unknown)return (Route.Direct,null);
        bool legacy=api is Api.DX9 or Api.DX10 or Api.OpenGL;
        bool feed=legacy||x64==false||nativeDlss==false;
        return engine switch
        {
            Engine.Turkey when api is Api.DX10 or Api.OpenGL=>(Route.Unsupported,"UnsupportedTip"),
            Engine.HsfOnly when api==Api.DX10||api==Api.DX12&&x64==false=>(Route.Unsupported,"UnsupportedTip"),

            Engine.Paid15 or Engine.Paid16 when legacy||x64==false=>(Route.Helper,"PaidHost"),
            Engine.Turkey when api==Api.DX9=>(Route.Helper,x64==false?"Turkey32":"TurkeyVk"),
            Engine.Turkey when x64==false=>(Route.Helper,"TurkeyHost"),
            Engine.Chicken when chicken7&&x64==false=>(Route.Helper,"Chicken32"),

            Engine.Chicken when !chicken7&&(feed||api!=Api.DX12)=>(Route.Experimental,"ChickenOther"),
            Engine.ShortFuse when api!=Api.DX12||feed=>(Route.Experimental,"ShortFuse"),
            Engine.Lecram when feed=>(Route.Experimental,"FreeLecramEvidence"),
            Engine.Lecram when bridge&&api is Api.DX11 or Api.Vulkan=>(Route.Experimental,"FreeBridge"),
            Engine.OptiScaler when api==Api.DX9&&x64!=false=>(Route.Experimental,"Dx9"),
            Engine.OptiScaler when legacy||x64==false=>(Route.Experimental,"OptiFork"),
            Engine.HsfOnly when api==Api.OpenGL=>(Route.Experimental,"HsfGl"),
            Engine.HsfOnly when api==Api.Vulkan&&x64==false=>(Route.Experimental,"HsfVk32"),
            _=>(Route.Direct,null)
        };
    }
}

public partial class MainWindow
{
    public static readonly DependencyProperty RouteBadgeProperty=DependencyProperty.RegisterAttached(
        "RouteBadge",typeof(string),typeof(MainWindow),new PropertyMetadata(""));
    public static string GetRouteBadge(DependencyObject obj)=>(string)obj.GetValue(RouteBadgeProperty);
    public static void SetRouteBadge(DependencyObject obj,string value)=>obj.SetValue(RouteBadgeProperty,value);

    void FilterEngines()
    {
        (RadioButton tile,Engine engine)[] choices=[(F5,Engine.OptiScaler),(Sf,Engine.ShortFuse),
            (Lc,Engine.Lecram),(Dfc,Engine.Chicken),(Turkey,Engine.Turkey),(HsfOnly,Engine.HsfOnly),
            (Paid15,Engine.Paid15),(Paid16,Engine.Paid16)];
        foreach(var (tile,engine) in choices)
        {
            var (route,reason)=Routes.For(engine,SelectedApi,game?.X64,
                game==null?null:Dlss.IsChecked==true,lib.Dfc7,Lc.IsChecked==true&&UseBridge.IsChecked==true);
            var available=engine is not (Engine.Paid15 or Engine.Paid16)||lib.Paid.Has(engine);
            tile.IsEnabled=available&&route!=Route.Unsupported;
            SetRouteBadge(tile,route.ToString());
            ToolTipService.SetShowOnDisabled(tile,true);
            string tip=reason==null?"":Ui.Get("Routes."+reason);
            if(route==Route.Experimental&&engine is Engine.OptiScaler or Engine.Lecram)
            {
                string? detail=SelectedApi switch
                {
                    Api.DX10=>game?.X64 switch{true=>"Dx10Host",false=>"Dx10Feed",_=>"Dx10Preview"},
                    Api.DX9 when reason!="Dx9"=>"Dx9",
                    Api.OpenGL=>"GlFeed",
                    _ when game?.X64==false=>"Feeder32",
                    _=>null
                };
                if(detail!=null)tip+=" "+Ui.Get("Routes."+detail);
            }
            if(engine is Engine.Paid15 or Engine.Paid16)tip=(Ui.Get("Guide.OptionalPaidDLSS5NRBuild",PaidLibrary.Folder(engine))+" "+tip).Trim();
            tile.ToolTip=tip==""?null:tip;
        }
        if(receipt!=null||!choices.Any(x=>x.tile.IsChecked==true&&!x.tile.IsEnabled))return;
        var prior=guard;
        guard=true;
        try
        {
            (lib.Dfc7?Dfc:F5).IsChecked=true;
            Hdr.IsChecked=UseBridge.IsChecked=Hsf.IsChecked=FrameWarp.IsChecked=FG.IsChecked=MFG.IsChecked=false;
            hdr=warp=null;
        }
        finally{guard=prior;}
    }
}
