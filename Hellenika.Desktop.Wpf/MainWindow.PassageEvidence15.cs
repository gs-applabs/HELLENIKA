using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private void PassageEvidence15_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.SelectedWork is not { } work||_viewModel.CurrentSection is not { } section||
            _viewModel.CurrentBook is not { } book)return;

        var layout=new DockPanel{Margin=new Thickness(16)};
        var header=new StackPanel();
        DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        string citation=SourceBibliography.PassageCitation(work,section);
        header.Children.Add(new TextBlock{Text=citation,FontSize=17,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        header.Children.Add(new TextBlock{Text="Τοπική τεκμηρίωση · οι βιβλιογραφικές αναφορές δεν είναι κατ’ ανάγκη ενεργές πηγές ή ανεξάρτητοι μάρτυρες.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,8)});
        var status=new TextBlock{Text=SourceBibliography.TranslationStatus(section),TextWrapping=TextWrapping.Wrap};
        header.Children.Add(status);
        AutomationProperties.SetName(status,"Κατάσταση διαθέσιμων κειμένων");

        var actions=new WrapPanel{Margin=new Thickness(0,8,0,8)};
        var copy=new Button{Content="Αντιγραφή παραπομπής"};
        var compare=new Button{Content="Αντιπαραβολή EL/EN"};
        actions.Children.Add(copy);actions.Children.Add(compare);header.Children.Add(actions);
        var tabs=new TabControl();layout.Children.Add(tabs);
        TextBox ReadOnly(string name,string text)
        {
            var box=new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,FontSize=14};
            AutomationProperties.SetName(box,name);return box;
        }
        string active=book.Sources.Count==0?"Δεν έχουν καταχωριστεί ενεργές πηγές για το έργο.":
            string.Join("\n\n",book.Sources.Select(s=>s.Text));
        tabs.Items.Add(new TabItem{Header="Ενεργές πηγές έργου",Content=ReadOnly("Ενεργές πηγές και άδειες έργου",active)});
        var browse=new Grid();
        browse.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        browse.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        browse.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var bar=new WrapPanel{Margin=new Thickness(0,4,0,4)};
        var all=new CheckBox{Content="Όλες οι αναφορές του έργου",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4)};
        var count=new TextBlock{Margin=new Thickness(8,4,0,4),TextWrapping=TextWrapping.Wrap};
        AutomationProperties.SetLiveSetting(count,AutomationLiveSetting.Polite);
        bar.Children.Add(all);bar.Children.Add(count);browse.Children.Add(bar);
        var list=new ListBox();
        ConfigureReferenceList15(list,nameof(SourceBibliography.Reference.Caption));
        AutomationProperties.SetName(list,"Καταγεγραμμένες βιβλιογραφικές αναφορές");
        Grid.SetRow(list,1);browse.Children.Add(list);
        var details=ReadOnly("Πλήρης βιβλιογραφική αναφορά και προέλευση","");
        Grid.SetRow(details,2);browse.Children.Add(details);
        tabs.Items.Add(new TabItem{Header="Βιβλιογραφικές αναφορές",Content=browse});
        if(section.HasRecoveredSource)
            tabs.Items.Add(new TabItem{Header="Αποκατεστημένη ανάγνωση",Content=ReadOnly("Αρχική ανάγνωση και τεκμηρίωση αποκατάστασης",
                ReadingSection.SourceRecoveryNotice+"\n\n"+section.SourceRecoveryNote)});
        IReadOnlyList<SourceBibliography.Reference> rows=[];
        string? failure=null;
        try{rows=SourceBibliography.ReferencesFor(work.Id);}
        catch(Exception ex) when(ex is IOException or InvalidDataException or System.Text.Json.JsonException)
        {failure="Δεν ήταν δυνατή η ανάγνωση της τοπικής βιβλιογραφίας. "+ex.Message;}
        void Refresh()
        {
            var shown=all.IsChecked==true?rows.ToArray():rows.Where(r=>r.Covers(section.Ref)).ToArray();
            list.ItemsSource=shown;
            count.Text=failure??$"{shown.Length:N0} καταγραφές · {rows.Count:N0} στο έργο";
            details.Text=shown.Length==0?"Δεν υπάρχουν καταγεγραμμένες αναφορές στο επιλεγμένο πεδίο. Αυτό δεν σημαίνει ότι δεν υπάρχουν άλλες εκδόσεις.":"Επιλέξτε αναφορά.";
            if(shown.Length>0)list.SelectedIndex=0;
        }
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is SourceBibliography.Reference selected)details.Text=selected.Detail;};
        all.Checked+=(_,_)=>Refresh();all.Unchecked+=(_,_)=>Refresh();
        Refresh();
        var copySource=new Button{Content="Αντιγραφή επιλεγμένης αναφοράς",IsEnabled=list.SelectedItem!=null};
        actions.Children.Add(copySource);
        list.SelectionChanged+=(_,_)=>copySource.IsEnabled=list.SelectedItem!=null;
        var dialog=ReferenceWindow("Τεκμηρίωση χωρίου και εκδόσεων",layout,900,740);
        var close=new Button{Content="Κλείσιμο",IsCancel=true};actions.Children.Add(close);
        close.Click+=(_,_)=>dialog.Close();
        void Copy(string text)
        {
            try{Clipboard.SetText(text);}
            catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show(dialog,"Το πρόχειρο δεν είναι διαθέσιμο.","Παραπομπή");}
        }
        copy.Click+=(_,_)=>Copy(citation+"\n"+SourceBibliography.TranslationStatus(section));
        copySource.Click+=(_,_)=>{if(list.SelectedItem is SourceBibliography.Reference selected)Copy(citation+"\n\n"+selected.Detail);};
        compare.Click+=(_,_)=>{dialog.Close();ParagraphComparison_OnClick(compare,new RoutedEventArgs());};
        ShowEvidenceDialog15(dialog,("20-passage-active-sources.png",null),
            ("21-passage-consultation.png",()=>tabs.SelectedIndex=1));
    }
}
