using System.Windows;
using System.Windows.Controls;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private sealed record CorpusSearchScope15(string Language,string? AuthorId,string? Genre)
    {
        internal bool Includes(WorkRecord work)=>(AuthorId==null||work.AuthorId==AuthorId)
            &&(Genre==null||work.Genre==Genre);
        internal bool IncludesLanguage(string language)=>Language=="Όλες οι γλώσσες"||Language==language;
    }

    // Scope selection precedes corpus scanning; no search terms or personal data
    // are written to the persistent corpus index.
    private CorpusSearchScope15? SelectCorpusSearchScope15(string query,bool wordMode)
    {
        var panel=new StackPanel{Margin=new Thickness(18)};
        panel.Children.Add(new TextBlock{Text=(wordMode?"Ακριβής λέξη: ":"Πλήρες κείμενο: ")+query,
            TextWrapping=TextWrapping.Wrap,FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,12)});
        var languages=new ComboBox{ItemsSource=new[]{"Όλες οι γλώσσες","Αρχαίο","Νέα ελληνικά","English"},SelectedIndex=0,Margin=new Thickness(0,3,0,10)};
        var authorChoices=new List<AuthorIndexItem>{new(){Id="",Name="Όλοι οι συγγραφείς"}};
        authorChoices.AddRange(_viewModel.AllAuthors.OrderBy(a=>GreekAlphabet.SortKey(a.Name),StringComparer.Ordinal));
        var authors=new ComboBox{ItemsSource=authorChoices,DisplayMemberPath="Name",SelectedIndex=0,IsTextSearchEnabled=true};
        var genres=new ComboBox{ItemsSource=new[]{"Όλα τα είδη"}.Concat(_repository.Works.Select(w=>w.Genre)
            .Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).OrderBy(s=>s,StringComparer.CurrentCulture)).ToArray(),SelectedIndex=0,Margin=new Thickness(0,3,0,10)};
        void Field(string label,Control input)
        {
            panel.Children.Add(new TextBlock{Text=label});
            System.Windows.Automation.AutomationProperties.SetName(input,label);
            panel.Children.Add(input);
        }
        Field("Γλώσσα κειμένου",languages);Field("Συγγραφέας",authors);Field("Είδος έργου",genres);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,10)};
        panel.Children.Add(status);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var go=new Button{Content="Αναζήτηση",IsDefault=true};
        var close=new Button{Content="Ακύρωση",IsCancel=true};
        actions.Children.Add(go);actions.Children.Add(close);panel.Children.Add(actions);
        var dialog=ReferenceWindow("Πεδίο αναζήτησης βιβλιοθήκης",panel,540,440);
        CorpusSearchScope15 Scope()=>new(languages.SelectedItem as string??"Όλες οι γλώσσες",
            authors.SelectedItem is AuthorIndexItem a&&!string.IsNullOrEmpty(a.Id)?a.Id:null,
            genres.SelectedIndex>0?genres.SelectedItem as string:null);
        void Count()
        {
            var scope=Scope();int total=_repository.Works.Count(scope.Includes);
            status.Text=$"{total:N0} έργα στο επιλεγμένο πεδίο";go.IsEnabled=total>0;
        }
        authors.SelectionChanged+=(_,_)=>Count();genres.SelectionChanged+=(_,_)=>Count();
        go.Click+=(_,_)=>dialog.DialogResult=true;
        Count();
        return dialog.ShowDialog()==true?Scope():null;
    }
}
