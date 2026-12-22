using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Automation;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private sealed record CorpusResultsSurface15(Window Dialog,ListBox Rows,TextBlock Status,
        ProgressBar Progress,Button Cancel,Button Open);

    private CorpusResultsSurface15 CreateCorpusResults15(string query,string scopeCaption,bool wordMode)
    {
        var rows=new ListBox{Margin=new Thickness(4),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        ScrollViewer.SetHorizontalScrollBarVisibility(rows,ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(rows,ScrollBarVisibility.Auto);
        VirtualizingPanel.SetIsVirtualizing(rows,true);
        VirtualizingPanel.SetVirtualizationMode(rows,VirtualizationMode.Recycling);
        var text=new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty,new Binding(nameof(CorpusScanner15.Hit.Caption)));
        text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        text.SetValue(TextBlock.MarginProperty,new Thickness(8,6,8,6));
        rows.ItemTemplate=new DataTemplate{VisualTree=text};
        AutomationProperties.SetName(rows,"Αποτελέσματα αναζήτησης βιβλιοθήκης");
        var panel=new DockPanel{Margin=new Thickness(12)};
        var top=new StackPanel();
        top.Children.Add(new TextBlock{Text=(wordMode?"Ακριβής λέξη: ":"Πλήρες κείμενο: ")+query,
            TextWrapping=TextWrapping.Wrap,FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(4)});
        top.Children.Add(new TextBlock{Text=scopeCaption,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,0,4,4)});
        var status=new TextBlock{Text="Αναζήτηση…",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};
        var progress=new ProgressBar{Minimum=0,Maximum=1,Height=7,Margin=new Thickness(4)};
        AutomationProperties.SetName(progress,"Πρόοδος αναζήτησης βιβλιοθήκης");
        AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        top.Children.Add(status);top.Children.Add(progress);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=new Button{Content="Διακοπή αναζήτησης",Margin=new Thickness(4)};
        var open=new Button{Content="Άνοιγμα χωρίου",Margin=new Thickness(4),IsEnabled=false};
        var close=new Button{Content="Κλείσιμο",Margin=new Thickness(4)};
        actions.Children.Add(cancel);actions.Children.Add(open);actions.Children.Add(close);
        DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
        panel.Children.Add(rows);
        var dialog=ReferenceWindow(wordMode?"Ακριβής λέξη · βιβλιοθήκη":"Αναζήτηση βιβλιοθήκης",panel,860,560);
        rows.SelectionChanged+=(_,_)=>open.IsEnabled=rows.SelectedItem is CorpusScanner15.Hit;
        close.Click+=(_,_)=>dialog.Close();
        dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;dialog.Close();}};
        return new(dialog,rows,status,progress,cancel,open);
    }

    private static void ShowCorpusResult15(CorpusResultsSurface15 surface,CorpusScanner15.Result result)
    {
        surface.Rows.ItemsSource=result.Hits;
        surface.Progress.Value=result.Total==0?0:(double)result.Done/result.Total;
        surface.Status.Text=$"{result.Hits.Length:N0}/{result.Matches:N0} ευρήματα κατά συνάφεια · {result.Done:N0}/{result.Total:N0} έργα · {result.Failed:N0} σφάλματα · {result.Cached:N0} από ευρετήριο"+
            (result.Matches>result.Hits.Length?" · Περιορίστε το πεδίο για περισσότερα σχετικά αποτελέσματα (όριο 300).":"");
        surface.Cancel.IsEnabled=false;
        if(result.Hits.Length>0)surface.Rows.SelectedIndex=0;
    }

    private void CaptureCorpusResults15()
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        // Native preview only from actual synthetic fixture rows; never real book
        // text in a distributable CI screenshot.
        var ids=_repository.Works.Where(w=>w.Id.StartsWith("ci-",StringComparison.Ordinal)).Take(4)
            .Select(w=>w.Id).ToHashSet(StringComparer.Ordinal);
        if(ids.Count!=4)throw new InvalidOperationException("Synthetic result fixture required");
        var result=CorpusScanner15.Scan(_repository,ProfilePaths.SearchIndex,"δοκιμή",false,
            w=>ids.Contains(w.Id),_=>true,CancellationToken.None);
        if(result.Failed!=0||result.Hits.Length!=4)throw new InvalidOperationException("Actual fixture search failed");
        var surface=CreateCorpusResults15("δοκιμή","Όλες οι γλώσσες · 4 συνθετικά έργα CI",false);
        ShowCorpusResult15(surface,result);
        if(!surface.Open.IsEnabled||surface.Rows.SelectedIndex!=0)
            throw new InvalidOperationException("Result opening action is unavailable");
        ShowEvidenceDialog15(surface.Dialog,("25-corpus-results.png",null));
    }
}
