using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private void RestorePanelLayout15()
    {
        _panelLayout15=_viewModel.PanelLayout15.Normalize();
        ApplyNavigation15();
        ApplyReaderPanels15(ActualWidth);
    }
    private void RememberNavigationWidth15()
    {
        // Focus mode deliberately has a zero-width navigation column.
        if(_focused||!_panelLayout15.NavigationOpen||!IsLoaded||!IsVisible||
            WindowState==WindowState.Minimized||NavColumn.ActualWidth<=0)return;
        double width=ReaderPanelLayout15.BoundNavigationWidth(NavColumn.ActualWidth);
        _navigationWidth=new GridLength(width);
        _panelLayout15=_panelLayout15 with {NavigationWidth=width};
    }
    private void ApplyNavigation15()
    {
        bool open=_panelLayout15.NavigationOpen&&!_focused;
        _navigationWidth=new GridLength(_panelLayout15.NavigationWidth);
        NavColumn.MinWidth=open?150:0;
        NavColumn.MaxWidth=open?360:double.PositiveInfinity;
        NavColumn.Width=open?_navigationWidth:new GridLength(0);
        LeftSplitterColumn.Width=new GridLength(open?6:0);
        NavigationPanel.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        UpdatePanelButtons15();
    }
    private void ApplyReaderPanels15(double width)
    {
        var visible=_panelLayout15.VisiblePanels(width,_distractionFree);
        TocPanel.Visibility=visible.Toc?Visibility.Visible:Visibility.Collapsed;
        SidePanel.Visibility=visible.Side?Visibility.Visible:Visibility.Collapsed;
        TocPanel.Width=width<ReaderPanelLayout15.CompactWidth?180:220;
        SidePanel.Width=width<ReaderPanelLayout15.CompactWidth?240:290;
        UpdatePanelButtons15();
    }

    private void UpdatePanelButtons15()
    {
        SetPanelButton15(NavigationButton,NavigationStateMark15,!_focused&&_panelLayout15.NavigationOpen,
            _panelLayout15.NavigationOpen,"πλευρικό μενού",_focused);
        SetPanelButton15(TocToggle15,TocStateMark15,TocPanel.Visibility==Visibility.Visible,
            _panelLayout15.TocOpen,"περιεχόμενα",_distractionFree);
        SetPanelButton15(NotesToggle15,NotesStateMark15,SidePanel.Visibility==Visibility.Visible,
            _panelLayout15.SideOpen,"σημειώσεις και πηγές",_distractionFree);
    }
    private static void SetPanelButton15(Button button,TextBlock mark,bool visible,bool requested,string label,bool temporary)
    {
        button.Tag=visible?"open":"closed";
        mark.Visibility=visible?Visibility.Visible:Visibility.Hidden;
        string status=visible?"Εμφανίζεται":temporary?"Προσωρινά κρυφό λόγω εστίασης":requested?"Προσωρινά κρυφό στη συμπαγή διάταξη":"Κρυφό";
        string action=visible?"Απόκρυψη: "+label:"Εμφάνιση: "+label;
        AutomationProperties.SetItemStatus(button,status);
        AutomationProperties.SetHelpText(button,action+" · "+status);
        button.ToolTip=action+" · "+status;
    }
    private void ReaderLayoutPreset15_OnClick(object sender,RoutedEventArgs e)
    {
        if(sender is not MenuItem {Tag:string preset})return;
        if(_distractionFree)ToggleDistractionFree();
        RememberNavigationWidth15();
        _panelLayout15=_panelLayout15.ApplyPreset(preset);
        if(!_focused)ApplyNavigation15();
        ApplyReaderPanels15(ActualWidth);
        // Existing autosave will commit the same protected reader profile.
    }
    internal void VerifyPanelLayout15(string? visualFolder)
    {
        var saved=_panelLayout15;
        try
        {
            _panelLayout15=new ReaderPanelLayout15(240,true,true,true,true);
            ApplyReaderPanels15(1600);
            if(TocPanel.Visibility!=Visibility.Visible||SidePanel.Visibility!=Visibility.Visible)
                throw new InvalidOperationException("Wide reader must allow both panels");
            ApplyReaderPanels15(960);
            if(TocPanel.Visibility!=Visibility.Collapsed||SidePanel.Visibility!=Visibility.Visible)
                throw new InvalidOperationException("Compact reader must retain last requested side");
            if(!Equals(NotesToggle15.Tag,"open")||!Equals(TocToggle15.Tag,"closed")||
                NotesStateMark15.Visibility!=Visibility.Visible||TocStateMark15.Visibility!=Visibility.Hidden||
                AutomationProperties.GetItemStatus(TocToggle15)!="Προσωρινά κρυφό στη συμπαγή διάταξη")
                throw new InvalidOperationException("Compact panel visual/accessible state mismatch");
            if(!string.IsNullOrWhiteSpace(visualFolder))
                CaptureVisualEvidence15(visualFolder,"03-reader-compact-notes.png");
            _panelLayout15=_panelLayout15.ToggleToc(960);
            ApplyReaderPanels15(960);
            if(TocPanel.Visibility!=Visibility.Visible||SidePanel.Visibility!=Visibility.Collapsed)
                throw new InvalidOperationException("Compact reader must allow switching panels");
            if(!Equals(TocToggle15.Tag,"open")||!Equals(NotesToggle15.Tag,"closed")||
                TocStateMark15.Visibility!=Visibility.Visible||NotesStateMark15.Visibility!=Visibility.Hidden||
                AutomationProperties.GetItemStatus(TocToggle15)!="Εμφανίζεται")
                throw new InvalidOperationException("Switched panel visual/accessible state mismatch");
            if(!string.IsNullOrWhiteSpace(visualFolder))
                CaptureVisualEvidence15(visualFolder,"04-reader-compact-toc.png");
        }
        finally
        {
            _panelLayout15=saved;
            ApplyReaderPanels15(ActualWidth);
        }
    }
}
