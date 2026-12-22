using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Threading;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    internal void VerifyCatalogueHeight15(string? folder)
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        double oldWidth=Width,oldHeight=Height;
        bool oldExpanded=InstalledCoverage15.IsExpanded;
        void Settle()
        {
            UpdateLayout();
            var frame=new DispatcherFrame();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);UpdateLayout();
        }
        double Available()=>CatalogueTiles15.IsVisible?CatalogueTiles15.ActualHeight:CatalogueList15.ActualHeight;
        try
        {
            Width=MinWidth;Height=MinHeight;
            InstalledCoverage15.IsExpanded=false;
            Settle();
            double collapsed=Available();
            if(collapsed<35||Grid.GetRow(SelectionCardActions15)!=1)
                throw new InvalidOperationException($"Compact catalogue has no usable results area: {collapsed:F1} DIP; panel={LibraryPanel.ActualHeight:F1}; controls={CatalogueControls15.ActualHeight:F1}; limit={CatalogueControls15.MaxHeight:F1}; tiles={CatalogueTiles15.Visibility}; list={CatalogueList15.Visibility}");
            if(string.IsNullOrWhiteSpace(InstalledCoverage15.Header as string))
                throw new InvalidOperationException("Coverage heading is empty");
            foreach(var list in new[]{CatalogueTiles15,CatalogueList15})
            {
                var peer=FrameworkElementAutomationPeer.CreatePeerForElement(list);
                if(peer==null||string.IsNullOrWhiteSpace(peer.GetName()))
                    throw new InvalidOperationException("Catalogue results missing accessible name");
            }
            if(!string.IsNullOrWhiteSpace(folder))
                CaptureVisualEvidence15(folder,"23-catalogue-minimum.png");
            InstalledCoverage15.IsExpanded=true;Settle();
            double expanded=Available();
            if(expanded>collapsed+1)
                throw new InvalidOperationException("Expanding coverage unexpectedly increased available results area");
            if(!string.IsNullOrWhiteSpace(folder))
            {
                CaptureVisualEvidence15(folder,"24-catalogue-coverage-expanded.png");
                File.WriteAllText(Path.Combine(folder,"catalogue-layout.json"),JsonSerializer.Serialize(new{
                    scope="native fixture layout; DIP, not physical monitor DPI",
                    width=ActualWidth,height=ActualHeight,collapsedResultsHeight=collapsed,expandedResultsHeight=expanded,
                    coverageHeader=InstalledCoverage15.Header,actionCount=SelectionCardActions15.Children.Count
                },new JsonSerializerOptions{WriteIndented=true}));
            }
        }
        finally
        {
            Width=oldWidth;Height=oldHeight;InstalledCoverage15.IsExpanded=oldExpanded;Settle();
        }
    }
}
