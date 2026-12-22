using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Threading;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private Control[] ReaderKeyboardPanes15()=>new Control[]{
        LeftTypeset.IsVisible?LeftTypeset:LeftReader,
        RightTypeset.IsVisible?RightTypeset:RightReader,
        ThirdTypeset.IsVisible?ThirdTypeset:ThirdReader
    };
    private static bool KeyboardEligible15(Control c)=>c.IsVisible&&c.IsEnabled&&c.Focusable;
    private void FocusPrimaryReader15()
    {
        ReaderKeyboardPanes15().FirstOrDefault(KeyboardEligible15)?.Focus();
    }
    private Control[] KeyboardRegions15()
    {
        var regions=new List<Control>();
        if(!_focused)regions.AddRange(new Control[]{SearchBox,CatalogueTiles15,CatalogueList15});
        else
        {
            regions.Add(FindBox);regions.Add(ReaderTocList15);
            regions.AddRange(ReaderKeyboardPanes15());regions.Add(ReaderNote15);
        }
        regions.Add(FocusButton);regions.Add(ExportMenuButton);
        return regions.Where(KeyboardEligible15).Distinct().ToArray();
    }
    private void CycleKeyboardRegion15(bool backward)
    {
        var regions=KeyboardRegions15();
        if(regions.Length==0)return;
        int index=Array.FindIndex(regions,c=>c.IsKeyboardFocusWithin);
        int next=index<0?(backward?regions.Length-1:0):(index+(backward?regions.Length-1:1))%regions.Length;
        regions[next].Focus();
    }
    private void KeyboardHelp15_OnClick(object sender,RoutedEventArgs e)
    {
        var root=new DockPanel{Margin=new Thickness(16)};
        var close=new Button{Content="Κλείσιμο",IsCancel=true,HorizontalAlignment=HorizontalAlignment.Right};
        DockPanel.SetDock(close,Dock.Bottom);root.Children.Add(close);
        var body=new StackPanel();
        body.Children.Add(new TextBlock{Text="Πλοήγηση χωρίς ποντίκι",FontSize=22,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        foreach(var (key,caption) in new (string,string)[]{
            ("F6 / Shift+F6","Επόμενη / προηγούμενη ορατή περιοχή"),
            ("F11 / Esc","Αναγνωστήριο / επιστροφή στη βιβλιοθήκη"),
            ("F10","Ανάγνωση χωρίς περισπασμούς"),
            ("Ctrl+F / Ctrl+Shift+F","Κατάλογος / εύρεση μέσα στο έργο"),
            ("Alt+← / Alt+→","Προηγούμενη / επόμενη ενότητα"),
            ("Ctrl+G","Μετάβαση σε ενότητα"),
            ("Ctrl++ / Ctrl+− / Ctrl+0","Μέγεθος κειμένου / επαναφορά"),
            ("Ctrl+D / Ctrl+S","Σελιδοδείκτης / αποθήκευση σημείωσης"),
            ("Ctrl+E","Μενού εξαγωγής")
        })
        {
            var row=new Grid{Margin=new Thickness(0,7,0,0)};
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(154)});
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var left=new TextBlock{Text=key,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,8,0)};
            left.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
            var right=new TextBlock{Text=caption,TextWrapping=TextWrapping.Wrap};
            Grid.SetColumn(right,1);row.Children.Add(left);row.Children.Add(right);body.Children.Add(row);
        }
        root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var dialog=ReferenceWindow("Συντομεύσεις πληκτρολογίου",root,640,550);
        close.Click+=(_,_)=>dialog.Close();
        ShowEvidenceDialog15(dialog,("31-keyboard-help.png",null));
    }

    internal void VerifyKeyboardRegions15(string? folder)
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        // Runs after the real minimum triple reader smoke, before theme matrix.
        if(!_focused||!_viewModel.IsTriple)throw new InvalidOperationException("Reader keyboard smoke requires triple reader");
        void Settle()
        {
            UpdateLayout();var frame=new DispatcherFrame();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);UpdateLayout();
        }
        var rows=new List<object>();
        foreach(bool quiet in new[]{false,true})
        {
            if(_distractionFree!=quiet)ToggleDistractionFree();
            Settle();
            var regions=KeyboardRegions15();
            if(regions.Length<3||ReaderKeyboardPanes15().Any(c=>!regions.Contains(c)))
                throw new InvalidOperationException("Keyboard regions omit visible reader pane");
            if(quiet&&regions.Any(c=>!ReaderKeyboardPanes15().Contains(c)))
                throw new InvalidOperationException("Hidden chrome in distraction-free keyboard regions");
            foreach(var region in regions)
            {
                var peer=FrameworkElementAutomationPeer.CreatePeerForElement(region);
                if(peer==null||string.IsNullOrWhiteSpace(peer.GetName()))
                    throw new InvalidOperationException("Unnamed keyboard region "+region.Name);
            }
            FocusPrimaryReader15();Settle();
            if(!ReaderKeyboardPanes15()[0].IsKeyboardFocusWithin)
                throw new InvalidOperationException("Primary reader did not receive focus");
            int first=Array.FindIndex(regions,c=>c.IsKeyboardFocusWithin);
            for(int i=1;i<=regions.Length;i++)
            {
                CycleKeyboardRegion15(false);Settle();
                if(!regions[(first+i)%regions.Length].IsKeyboardFocusWithin)
                    throw new InvalidOperationException("Forward keyboard region focus failed");
            }
            CycleKeyboardRegion15(true);Settle();
            if(!regions[(first+regions.Length-1)%regions.Length].IsKeyboardFocusWithin)
                throw new InvalidOperationException("Reverse keyboard region focus failed");
            rows.Add(new{distractionFree=quiet,regions=regions.Select(c=>c.Name).ToArray(),forward=regions.Length,reverse=1});
        }
        if(_distractionFree)ToggleDistractionFree();
        Settle();
        if(!string.IsNullOrWhiteSpace(folder))
            File.WriteAllText(Path.Combine(folder,"keyboard-regions.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
    }
}
