using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private sealed record AuthorWorkRow15(WorkRecord Work,string Key)
    {
        public string Caption=>$"{Work.Title} · {Work.Genre} · {Work.CoverageText}";
    }

    private void AuthorDetails15_OnClick(object sender,RoutedEventArgs e)
    {
        if(sender is FrameworkElement {DataContext:AuthorIndexItem author})
        {
            e.Handled=true;
            ShowAuthorDetails15(author.Id);
        }
    }

    private void ShowAuthorDetails15(string authorId)
    {
        var authors=_viewModel.AllAuthors.Where(a=>a.Id==authorId).Take(2).ToArray();
        if(authors.Length!=1)return;
        var author=authors[0];
        var works=_repository.Works.Where(w=>w.AuthorId==author.Id)
            .OrderBy(w=>GreekAlphabet.SortKey(w.Title),StringComparer.Ordinal).ToArray();
        var rows=works.Select(w=>new AuthorWorkRow15(w,w.SearchKey)).ToArray();
        var unique=_repository.Works.GroupBy(w=>w.Id,StringComparer.Ordinal).Where(g=>g.Count()==1)
            .Select(g=>g.Key).ToHashSet(StringComparer.Ordinal);

        var root=new DockPanel{Margin=new Thickness(16)};
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text=author.Name,FontSize=26,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,6)});
        top.Children.Add(InstalledGaugePanel(ViewModels.MainViewModel.InstalledWorkProgress(works,_repository.HasInstalledEdition),$"{works.Length:N0} έργα του τοπικού καταλόγου · πληρότητα αποδόσεων"));
        var chronology=ReferenceTools.Chronology.Where(x=>x.Id==author.Id).ToArray();
        var places=AuthorPlaces15.Where(x=>x.Id==author.Id).ToArray();
        var evidence=new List<string>();
        foreach(var period in chronology)
            evidence.Add(period.Dates+" · "+period.Note+Environment.NewLine+AuthorPeriod.Source);
        foreach(var place in places)
            evidence.Add(place.Place+" · "+place.Association+Environment.NewLine+place.Source);
        if(chronology.Length==0)evidence.Add("Δεν έχει καταχωριστεί τεκμηριωμένη χρονολόγηση.");
        if(places.Length==0)evidence.Add("Δεν έχει καταχωριστεί τεκμηριωμένος τόπος.");
        var metadata=new TextBox{Text=string.Join(Environment.NewLine+Environment.NewLine,evidence),IsReadOnly=true,
            TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,MaxHeight=145,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        System.Windows.Automation.AutomationProperties.SetName(metadata,"Χρονολόγηση, τόποι και πηγές συγγραφέα");
        top.Children.Add(new Expander{Header="Χρονολόγηση και γεωγραφική τεκμηρίωση",Content=metadata,Margin=new Thickness(0,0,0,8)});

        var filters=new WrapPanel();
        var query=new TextBox{MinWidth=215,MaxLength=250,Margin=new Thickness(0,0,8,4)};
        var genre=new ComboBox{ItemsSource=new[]{"Όλα τα είδη"}.Concat(works.Select(w=>w.Genre)
            .Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).OrderBy(s=>s,StringComparer.CurrentCulture)).ToArray(),
            SelectedIndex=0,MinWidth=140,Margin=new Thickness(0,0,8,4)};
        var language=new ComboBox{ItemsSource=new[]{"Όλες οι αποδόσεις","Πλήρη νέα ελληνικά","Πλήρη English","Χωρίς πλήρεις αποδόσεις"},SelectedIndex=0,MinWidth=175,Margin=new Thickness(0,0,0,4)};
        System.Windows.Automation.AutomationProperties.SetName(query,"Αναζήτηση έργων συγγραφέα");
        System.Windows.Automation.AutomationProperties.SetName(genre,"Είδος έργου");
        System.Windows.Automation.AutomationProperties.SetName(language,"Μεταφραστική κάλυψη έργου");
        filters.Children.Add(LabelledFilter15("Αναζήτηση έργων",query));
        filters.Children.Add(LabelledFilter15("Είδος",genre));
        filters.Children.Add(LabelledFilter15("Μεταφραστική κάλυψη",language));top.Children.Add(filters);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,6)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        top.Children.Add(status);

        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var open=new Button{IsEnabled=false,IsDefault=true};
        App15IconMotion.SetButtonCaption(open,"Άνοιγμα επιλεγμένου έργου","Book","M4,5 Q8,3 12,6 Q16,3 20,5 V19 Q16,17 12,20 Q8,17 4,19 Z M12,6 V20","AccentBrush");
        var catalogue=new Button{Content="Προβολή στη βιβλιοθήκη"};
        var close=new Button{Content="Κλείσιμο",IsCancel=true};
        actions.Children.Add(open);actions.Children.Add(catalogue);actions.Children.Add(close);
        DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
        var list=new ListBox();
        ConfigureReferenceList15(list,nameof(AuthorWorkRow15.Caption));
        VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(list,true);
        System.Windows.Automation.AutomationProperties.SetName(list,"Έργα του συγγραφέα");
        root.Children.Add(list);

        var dialog=ReferenceWindow("Στοιχεία συγγραφέα",root,940,690);
        void Refresh()
        {
            string g=genre.SelectedItem as string??"Όλα τα είδη";
            var words=GreekAlphabet.Words(query.Text);
            bool Coverage(WorkRecord w)=>language.SelectedIndex switch
            {
                1=>w.GreekTotal>0&&w.GreekTranslated==w.GreekTotal,
                2=>w.EnglishTotal>0&&w.EnglishTranslated==w.EnglishTotal,
                3=>(w.GreekTotal<=0||w.GreekTranslated<w.GreekTotal)&&(w.EnglishTotal<=0||w.EnglishTranslated<w.EnglishTotal),
                _=>true
            };
            var shown=rows.Where(r=>(g=="Όλα τα είδη"||r.Work.Genre==g)&&Coverage(r.Work)&&GreekAlphabet.HasAll(r.Key,words)).ToArray();
            list.ItemsSource=shown;
            status.Text=$"{shown.Length:N0} από {works.Length:N0} έργα";
            open.IsEnabled=false;
        }
        void Go()
        {
            if(list.SelectedItem is not AuthorWorkRow15 row||!unique.Contains(row.Work.Id))return;
            _viewModel.SelectedWork=row.Work;
            if(!_viewModel.CanExport){status.Text="Το επιλεγμένο έργο δεν είναι διαθέσιμο για ανάγνωση.";return;}
            _viewModel.OpenCurrentTab();dialog.Close();
            if(!_focused)ToggleReaderFocus();
        }
        list.SelectionChanged+=(_,_)=>open.IsEnabled=list.SelectedItem is AuthorWorkRow15 r&&unique.Contains(r.Work.Id);
        query.TextChanged+=(_,_)=>Refresh();
        genre.SelectionChanged+=(_,_)=>Refresh();language.SelectionChanged+=(_,_)=>Refresh();
        query.KeyDown+=(_,args)=>{if(args.Key==Key.Down&&list.Items.Count>0){list.SelectedIndex=0;list.Focus();args.Handled=true;}};
        list.MouseDoubleClick+=(_,_)=>Go();
        list.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Go();args.Handled=true;}};
        open.Click+=(_,_)=>Go();
        catalogue.Click+=(_,_)=>{dialog.Close();if(_focused)ToggleReaderFocus();_viewModel.BrowseAuthor(author.Id);};
        close.Click+=(_,_)=>dialog.Close();
        Refresh();
        ShowEvidenceDialog15(dialog,("26-author-details.png",()=>{if(list.Items.Count>0)list.SelectedIndex=0;}));
    }
}
