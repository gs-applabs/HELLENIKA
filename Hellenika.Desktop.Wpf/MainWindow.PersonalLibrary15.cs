using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.ViewModels;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    // One local, cross-book view of existing personal records. This window
    // does not modify annotations or perform an automatic reference migration.
    private void PersonalLibrary15_OnClick(object sender,RoutedEventArgs e)
    {
        var all=_viewModel.PersonalLibraryRows().Select(row=>(Row:row,Key:row.SearchKey)).ToArray();
        var panel=new DockPanel{Margin=new Thickness(16)};
        var header=new StackPanel();
        DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
        header.Children.Add(new TextBlock{Text="Προσωπικό ευρετήριο χωρίων",FontSize=21,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        header.Children.Add(new TextBlock{Text="Σημειώσεις, σελιδοδείκτες, επισημάνσεις και αποθηκευμένες θέσεις από όλα τα έργα. Τα δεδομένα παραμένουν στον υπολογιστή σας.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,9)});
        var filters=new WrapPanel();
        var kind=new ComboBox{ItemsSource=new[]{"Όλες οι καταχωρίσεις","Σημείωση","Σελιδοδείκτης","Επισήμανση","Θέση"},SelectedIndex=0,MinWidth=185,Margin=new Thickness(0,0,8,4)};
        var query=new TextBox{MinWidth=240,MaxLength=250,Margin=new Thickness(0,0,8,4),ToolTip="Συγγραφέας, έργο, αναφορά ή κείμενο σημείωσης"};
        System.Windows.Automation.AutomationProperties.SetName(kind,"Είδος προσωπικής καταχώρισης");
        System.Windows.Automation.AutomationProperties.SetName(query,"Αναζήτηση προσωπικών καταχωρίσεων");
        filters.Children.Add(LabelledFilter15("Είδος καταχώρισης",kind));
        filters.Children.Add(LabelledFilter15("Αναζήτηση",query));header.Children.Add(filters);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,5)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        header.Children.Add(status);

        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var open=new Button{IsEnabled=false,IsDefault=true};
        App15IconMotion.SetButtonCaption(open,"Άνοιγμα χωρίου","Next","M9,4 L17,12 L9,20","AccentBrush");
        var close=new Button{Content="Κλείσιμο",IsCancel=true};
        actions.Children.Add(open);actions.Children.Add(close);
        DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
        var body=new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star),MinWidth=230});
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star),MinWidth=180});
        var list=new ListBox();
        ConfigureReferenceList15(list,nameof(MainViewModel.PersonalLibraryRow.Caption));
        VirtualizingPanel.SetIsVirtualizing(list,true);
        VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(list,true);
        System.Windows.Automation.AutomationProperties.SetName(list,"Προσωπικές αναφορές χωρίων");
        body.Children.Add(list);
        var splitter=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch};
        Grid.SetColumn(splitter,1);body.Children.Add(splitter);
        var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        System.Windows.Automation.AutomationProperties.SetName(detail,"Πλήρες περιεχόμενο προσωπικής καταχώρισης");
        Grid.SetColumn(detail,2);body.Children.Add(detail);
        panel.Children.Add(body);

        var dialog=ReferenceWindow("Τα προσωπικά μου χωρία",panel,980,650);
        dialog.MinWidth=520;
        // The narrow view stacks the same list and detail rather than clipping
        // either pane. Wide mode retains the existing resizable columns.
        bool stacked=false;
        void Adapt(double width)
        {
            bool next=width<720;
            if(next==stacked)return;
            stacked=next;
            body.RowDefinitions.Clear();
            if(stacked)
            {
                body.ColumnDefinitions[0].MinWidth=0;
                body.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);
                body.ColumnDefinitions[1].Width=new GridLength(0);
                body.ColumnDefinitions[2].MinWidth=0;
                body.ColumnDefinitions[2].Width=new GridLength(0);
                body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(3,GridUnitType.Star)});
                body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2,GridUnitType.Star)});
                Grid.SetColumn(detail,0);Grid.SetRow(detail,1);
                detail.Margin=new Thickness(0,6,0,0);
                splitter.Visibility=Visibility.Collapsed;
            }
            else
            {
                body.ColumnDefinitions[0].MinWidth=230;
                body.ColumnDefinitions[0].Width=new GridLength(3,GridUnitType.Star);
                body.ColumnDefinitions[1].Width=new GridLength(8);
                body.ColumnDefinitions[2].MinWidth=180;
                body.ColumnDefinitions[2].Width=new GridLength(2,GridUnitType.Star);
                Grid.SetColumn(detail,2);Grid.SetRow(detail,0);
                detail.Margin=new Thickness(0);
                splitter.Visibility=Visibility.Visible;
            }
        }
        body.SizeChanged+=(_,args)=>Adapt(args.NewSize.Width);
        System.Windows.Automation.AutomationProperties.SetName(splitter,"Πλάτος λίστας προσωπικών χωρίων");
        void Refresh()
        {
            var words=GreekAlphabet.Words(query.Text);
            string selected=kind.SelectedItem as string??"Όλες οι καταχωρίσεις";
            var rows=all.Where(entry=>(selected=="Όλες οι καταχωρίσεις"||entry.Row.Kind==selected)&&GreekAlphabet.HasAll(entry.Key,words)).Select(entry=>entry.Row).ToArray();
            list.ItemsSource=rows;detail.Clear();open.IsEnabled=false;
            status.Text=$"{rows.Length:N0} από {all.Length:N0} προσωπικές καταχωρίσεις";
        }
        void Go()
        {
            if(list.SelectedItem is not MainViewModel.PersonalLibraryRow row)return;
            try
            {
                if(!_viewModel.OpenPersonalLibraryRow(row)){status.Text="Η αναφορά λείπει ή δεν είναι μοναδική. Η προσωπική καταχώριση διατηρήθηκε.";return;}
                dialog.Close();
                if(!_focused)ToggleReaderFocus();
            }
            catch(Exception ex){status.Text="Αδυναμία ανοίγματος χωρίου: "+ex.Message;}
        }
        list.SelectionChanged+=(_,_)=>{
            var row=list.SelectedItem as MainViewModel.PersonalLibraryRow;
            open.IsEnabled=row is {CatalogueMatch:true}&&!string.IsNullOrWhiteSpace(row.SectionRef);
            detail.Text=row==null?"":row.Caption+Environment.NewLine+Environment.NewLine+
                (string.IsNullOrWhiteSpace(row.Text)?"Δεν υπάρχει πρόσθετο κείμενο στην καταχώριση.":row.Text);
        };
        kind.SelectionChanged+=(_,_)=>Refresh();
        query.TextChanged+=(_,_)=>Refresh();
        query.KeyDown+=(_,args)=>{if(args.Key==Key.Down&&list.Items.Count>0){list.SelectedIndex=0;list.Focus();args.Handled=true;}};
        list.MouseDoubleClick+=(_,_)=>Go();
        list.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Go();args.Handled=true;}};
        open.Click+=(_,_)=>Go();
        close.Click+=(_,_)=>dialog.Close();
        Refresh();
        ShowEvidenceDialog15(dialog,
            ("27-personal-library.png",()=>{
                var note=list.Items.OfType<MainViewModel.PersonalLibraryRow>().FirstOrDefault(r=>r.Kind=="Σημείωση");
                if(note!=null)list.SelectedItem=note;
                else if(list.Items.Count>0)list.SelectedIndex=0;
            }),
            ("28-personal-library-compact.png",()=>{dialog.Width=560;dialog.Height=620;}));
    }
}
