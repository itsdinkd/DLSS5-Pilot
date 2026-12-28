using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Dlss5Pilot;

public partial class MainWindow
{
    int series=Testing.Scratch==null?0:40;
    internal static int Series(string name)
    {
        var m=Regex.Match(name,@"\bRTX\s*(20|30|40|50)\d{2}(?!\d)",RegexOptions.IgnoreCase);
        return m.Success?int.Parse(m.Groups[1].Value):0;
    }
    void InitExtras()
    {
        Editor.IsEnabled=IsRadeon||SupportedGpu;
        ApiBox.ItemContainerGenerator.StatusChanged+=(_,_)=>FilterApis();
        Factor.ItemContainerGenerator.StatusChanged+=(_,_)=>DisableItems(Factor,i=>!(hsfFactors&&i==0&&series==40));
        Loaded+=(_,_)=>{
            var gpu=radeon?.Name??GpuDevice.Current.Name;
            series=Series(gpu);GpuTitle.Text=gpu;GpuTitle.ToolTip=gpu;
            Editor.IsEnabled=!busy&&(IsRadeon||SupportedGpu);
            if(!SupportedGpu)
            {
                GpuWarning.Text=IsRadeon?A("Unsupported"):Ui.Get("Guide.OnlyNVIDIAGeForceRTX20");
                GpuWarning.Visibility=Visibility.Visible;
            }
            RenderPlan();
            if(Ui.Problem!=null)Tell(Ui.Problem);
            var marker=TourMarker;
            if(SupportedGpu&&!File.Exists(marker)&&IsVisible&&Guide.Visibility!=Visibility.Visible)
            {
                ShowWelcome();
            }
        };
        SizeChanged+=(_,_)=>{if(Guide.IsVisible)PositionGuide();};
        PreviewKeyDown+=(_,e)=>{
            if(Welcome.IsVisible && e.Key==Key.Escape){DismissWelcome(this,e);e.Handled=true;return;}
            if(!Guide.IsVisible)return;
            if(e.Key==Key.Escape)EndGuide(this,e);
            else if(e.Key==Key.Left)PreviousGuide(this,e);
            else if(e.Key==Key.Right)NextGuide(this,e);
            else if(e.Key is Key.Space or Key.Enter)
            {
                if(Keyboard.FocusedElement==SkipTour)EndGuide(this,e);
                else if(Keyboard.FocusedElement==BackTour)PreviousGuide(this,e);
                else NextGuide(this,e);
            }
            else if(e.Key==Key.Tab)return;
            else if(e.Key==Key.Down)CardScroll.LineDown();
            else if(e.Key==Key.Up)CardScroll.LineUp();
            else if(e.Key==Key.PageDown)CardScroll.PageDown();
            else if(e.Key==Key.PageUp)CardScroll.PageUp();
            e.Handled=true;};
    }
    string TourMarker=>System.IO.Path.Combine(Local.State,IsRadeon?"radeon-tour-seen.txt":"tour-seen.txt");
    internal void ShowWelcome()
    {
        Surface.IsEnabled=false;
        AllowDrop=false;
        Welcome.Visibility=Visibility.Visible;
        StartTour.Focus();
    }
    void DismissWelcome(object sender,RoutedEventArgs e)
    {
        Welcome.Visibility=Visibility.Collapsed;
        Surface.IsEnabled=true;
        AllowDrop=true;
        try{Local.Save(TourMarker,"1");}
        catch(IOException){}catch(UnauthorizedAccessException){}
        if(sender==StartTour)StartGuide();
        else Browse.Focus();
    }
    static void DisableItems(ComboBox box,Func<int,bool> allowed)
    {
        for(int i=0;i<box.Items.Count;i++)
            if(box.ItemContainerGenerator.ContainerFromIndex(i) is ComboBoxItem item)item.IsEnabled=allowed(i);
    }
    void FilterApis()
    {
        if(IsRadeon)
        {
            DisableItems(ApiBox,i=>game?.X64!=false||i!=(int)Api.DX12);
            return;
        }
        var options=game?.ReportApis??[];
        DisableItems(ApiBox,i=>options.Length==0||options.Contains((Api)i));
    }
    void RefreshExtras()
    {
        FilterApis();
        FilterEngines();
        SearchApi.Visibility=ShowIf(game!=null&&game.ReportApis.Length==0&&game.Block=="");
        var engines=new[]{F5,Sf,Lc,Dfc,Turkey,HsfOnly,Paid15,Paid16};
        foreach(var choice in engines)choice.Tag=null;
        Advice.Text=Ui.Get("Guide.ChooseOneEnginePaidProfiles");
        if(game==null||game.Block!=""||receipt!=null||series==0||SelectedApi==Api.Unknown)return;
        RadioButton? rec=null;
        if((!game.X64||SelectedApi is Api.DX9 or Api.DX10 or Api.OpenGL)&&lib.Dfc7)
        {rec=Dfc;Advice.Text=Ui.Get("Guide.ChickenSuppliesMotionAndIts");}
        else if(game.X64&&SelectedApi==Api.DX12&&Dlss.IsChecked==true)
        {rec=F5;Advice.Text=Ui.Get("Guide.NativeDLSSOnDX12Is");}
        else if(game.X64&&SelectedApi is Api.Vulkan or Api.DX11&&Dlss.IsChecked==true)
        {rec=Lc;Advice.Text=Ui.Get("Guide.LecramCanUseNativeDLSS");}
        else if(lib.Dfc7&&Dlss.IsChecked!=true)
        {rec=Dfc;Advice.Text=Ui.Get("Guide.ChickenCanSupplyMissingDLSS");}
        if(rec!=null)rec.Tag="recommended";
    }
    void SearchApiClick(object sender,RoutedEventArgs e)
    {
        if(game==null)return;
        var q=Regex.Replace(game.Name,@"[-_](Win64|WinGDK)[-_]Shipping$","",RegexOptions.IgnoreCase);
        Process.Start(new ProcessStartInfo("https://www.google.com/search?q="+Uri.EscapeDataString(q+" PC graphics API DirectX version Vulkan OpenGL")){UseShellExecute=true});
    }
    (FrameworkElement Element,string Title,string Body)[] steps=[];
    int step;
    void TourClick(object sender,RoutedEventArgs e){if(!busy)StartGuide();}
    internal void StartGuide()
    {
        Ui.Reload();
        SkipTour.Content=Ui.Get("Tour.Skip");
        BackTour.Content=Ui.Get("Tour.Back");
        if(Ui.Problem!=null)Tell(Ui.Problem);
        steps=IsRadeon?RadeonTour():[
            (TargetCard,Ui.Get("Tour.GameTitle"),Ui.Get("Tour.GameBody")),
            (CompatCard,Ui.Get("Tour.CompatibilityTitle"),Ui.Get("Tour.CompatibilityBody")),
            (F5,Ui.Get("Tour.OptiScalerTitle"),Ui.Get("Tour.OptiScalerBody")),
            (Sf,Ui.Get("Tour.ShortFuseTitle"),Ui.Get("Tour.ShortFuseBody")),
            (Lc,Ui.Get("Tour.LecramTitle"),Ui.Get("Tour.LecramBody")),
            (Dfc,Ui.Get("Tour.ChickenTitle"),Ui.Get("Tour.ChickenBody")),
            (Turkey,Ui.Get("Tour.TurkeyTitle"),Ui.Get("Tour.TurkeyBody")),
            (HsfOnly,Ui.Get("Tour.HsfTitle"),Ui.Get("Tour.HsfBody")),
            (Paid15,Ui.Get("Tour.Paid15Title"),Ui.Get("Tour.Paid15Body",PaidLibrary.Folder(Engine.Paid15))),
            (Paid16,Ui.Get("Tour.Paid16Title"),Ui.Get("Tour.Paid16Body",PaidLibrary.Folder(Engine.Paid16))),
            (GenCard.Visibility==Visibility.Visible?GenCard:NativeBox,Ui.Get("Tour.GenerationTitle"),Ui.Get("Tour.GenerationBody")),
            (PreviewCard,Ui.Get("Tour.ReviewTitle"),Ui.Get("Tour.ReviewBody")),
            (HelpCard,Ui.Get("Tour.HelpTitle"),Ui.Get("Tour.HelpBody")),
            (PerformanceHeading,Ui.Get("Performance.Title"),Ui.Get("Tour.PerformanceBody")),
            (BaselineInput,Ui.Get("Tour.BaseTitle"),Ui.Get("Tour.BaseBody")),
            (FpsGoal,Ui.Get("Tour.GoalTitle"),Ui.Get("Tour.GoalBody")),
            (CostTile,Ui.Get("Tour.CostTitle"),Ui.Get("Tour.CostBody")),
            (OutputTile,Ui.Get("Tour.OutputTitle"),Ui.Get("Tour.OutputBody")),
            (CaptureTile,Ui.Get("Tour.CaptureTitle"),Ui.Get("Tour.CaptureBody")),
            (HistoryButton,Ui.Get("Tour.RestoreTitle"),Ui.Get("Tour.RestoreBody"))
        ];
        Guide.Visibility=Visibility.Visible;
        Trail.BeginAnimation(Rectangle.StrokeDashOffsetProperty,new DoubleAnimation(0,-60,TimeSpan.FromSeconds(1.7)){RepeatBehavior=RepeatBehavior.Forever});
        step=0;ShowStep();
    }
    void ShowStep()
    {
        var t=steps[step];GuideTitle.Text=t.Title;GuideCopy.Text=t.Body;
        CardScroll.ScrollToTop();
        BackTour.IsEnabled=step>0;
        GuideCount.Text=Ui.Get("Tour.Counter",step+1,steps.Length);
        Next.Content=step==steps.Length-1?Ui.Get("Tour.Finish"):Ui.Get("Tour.Next");
        t.Element.BringIntoView(new Rect(-5,-12,t.Element.ActualWidth+10,t.Element.ActualHeight+24));
        Surface.UpdateLayout();PositionGuide();Next.Focus();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(PositionGuide));
    }
    internal void PositionGuide()
    {
        if(Guide.Visibility!=Visibility.Visible||step>=steps.Length)return;
        var target=steps[step].Element;
        var p=target.TranslatePoint(new Point(),Surface);
        double w=target.ActualWidth,h=target.ActualHeight;
        foreach(var arc in new FrameworkElement[]{FocusLine,Trail})
        {
            Canvas.SetLeft(arc,p.X-3);Canvas.SetTop(arc,p.Y-3);
            arc.Width=w+6;arc.Height=h+6;
        }
        Coach.Measure(new Size(398,double.PositiveInfinity));
        double ch=Coach.DesiredSize.Height,mx=Surface.ActualWidth-413,my=Surface.ActualHeight-ch-14;
        double left=p.X+w+15,top=p.Y;
        if(left>mx)
        {
            if(p.X>=425)left=p.X-413;
            else {left=(Surface.ActualWidth-398)/2;top=p.Y+h+15<=my?p.Y+h+15:p.Y-ch-15;}
        }
        Canvas.SetLeft(Coach,Math.Max(12,Math.Min(mx,left)));Canvas.SetTop(Coach,Math.Max(12,Math.Min(my,top)));
    }
    void PreviousGuide(object sender,RoutedEventArgs e){if(step>0){step--;ShowStep();}}
    internal void NextGuide(object sender,RoutedEventArgs e){if(++step>=steps.Length)EndGuide(sender,e);else ShowStep();}
    internal void EndGuide(object sender,RoutedEventArgs e)
    {
        Trail.BeginAnimation(Rectangle.StrokeDashOffsetProperty,null);Guide.Visibility=Visibility.Collapsed;
        Page.ScrollToTop();Browse.Focus();
    }
}
