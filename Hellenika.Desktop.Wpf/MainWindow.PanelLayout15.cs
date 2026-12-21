using System.Windows;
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
    }
    private void ApplyReaderPanels15(double width)
    {
        var visible=_panelLayout15.VisiblePanels(width,_distractionFree);
        TocPanel.Visibility=visible.Toc?Visibility.Visible:Visibility.Collapsed;
        SidePanel.Visibility=visible.Side?Visibility.Visible:Visibility.Collapsed;
        TocPanel.Width=width<ReaderPanelLayout15.CompactWidth?180:220;
        SidePanel.Width=width<ReaderPanelLayout15.CompactWidth?240:290;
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
            if(!string.IsNullOrWhiteSpace(visualFolder))
                CaptureVisualEvidence15(visualFolder,"03-reader-compact-notes.png");
            _panelLayout15=_panelLayout15.ToggleToc(960);
            ApplyReaderPanels15(960);
            if(TocPanel.Visibility!=Visibility.Visible||SidePanel.Visibility!=Visibility.Collapsed)
                throw new InvalidOperationException("Compact reader must allow switching panels");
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
