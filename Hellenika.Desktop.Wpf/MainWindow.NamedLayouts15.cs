using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private void NamedLayouts15_OnClick(object sender,RoutedEventArgs e)
    {
        RememberNavigationWidth15();
        var panel=new DockPanel{Margin=new Thickness(16)};
        var header=new StackPanel();
        header.Children.Add(new TextBlock{Text="Αποθηκευμένες διατάξεις αναγνωστηρίου",FontSize=18,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        header.Children.Add(new TextBlock{Text="Αποθηκεύονται μόνο τα πάνελ και το πλάτος πλοήγησης. Δεν αλλάζουν κείμενα, σημειώσεις, γραμματοσειρά ή αγαπημένα.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,10)});
        var name=new TextBox{MaxLength=64,Margin=new Thickness(0,4,0,6)};
        AutomationProperties.SetName(name,"Όνομα διάταξης");
        header.Children.Add(new TextBlock{Text="Όνομα διάταξης"});header.Children.Add(name);
        DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
        var bottom=new StackPanel();
        var actions=new WrapPanel();
        var save=new Button{Content="Αποθήκευση τρέχουσας"};
        var apply=new Button{Content="Εφαρμογή",IsEnabled=false};
        var remove=new Button{Content="Διαγραφή διάταξης",IsEnabled=false};
        var close=new Button{Content="Κλείσιμο",IsCancel=true};
        foreach(var button in new[]{save,apply,remove,close})actions.Children.Add(button);
        bottom.Children.Add(actions);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)};
        AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        bottom.Children.Add(status);DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
        var rows=new ListBox{DisplayMemberPath="Name",Margin=new Thickness(0,6,0,8)};
        AutomationProperties.SetName(rows,"Αποθηκευμένες διατάξεις");panel.Children.Add(rows);
        var dialog=ReferenceWindow("Αποθηκευμένες διατάξεις",panel,640,520);
        void Refresh(string? selected=null)
        {
            var entries=_viewModel.NamedLayouts15.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
            rows.ItemsSource=entries;
            if(selected!=null)rows.SelectedItem=entries.FirstOrDefault(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Name,selected));
            status.Text=$"{entries.Length}/{NamedReaderLayout15.Maximum} διατάξεις";
        }
        rows.SelectionChanged+=(_,_)=>{
            apply.IsEnabled=remove.IsEnabled=rows.SelectedItem is NamedReaderLayout15;
            if(rows.SelectedItem is NamedReaderLayout15 entry)name.Text=entry.Name;
        };
        save.Click+=(_,_)=>{
            if(NamedReaderLayout15.ValidName(name.Text) is not string valid){status.Text="Εισαγάγετε όνομα έως 64 χαρακτήρες.";return;}
            bool exists=_viewModel.NamedLayouts15.Any(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Name,valid));
            if(exists&&MessageBox.Show(dialog,"Αντικατάσταση μόνο της διάταξης «"+valid+"»;","Διάταξη",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            RememberNavigationWidth15();
            if(!_viewModel.StoreNamedLayout15(valid,_panelLayout15,exists)){status.Text="Το όριο διατάξεων έχει συμπληρωθεί.";return;}
            Refresh(valid);
            status.Text=SaveNow()?"Η διάταξη αποθηκεύτηκε.":"Η αλλαγή παραμένει στη μνήμη· δεν αποθηκεύτηκε στο προφίλ.";
        };
        apply.Click+=(_,_)=>{
            if(rows.SelectedItem is not NamedReaderLayout15 entry)return;
            if(_distractionFree)ToggleDistractionFree();
            _panelLayout15=entry.Layout.Normalize();
            if(!_focused)ApplyNavigation15();
            ApplyReaderPanels15(ActualWidth);
            _viewModel.SetPanelLayout15(_panelLayout15);
            bool saved=_viewModel.PersistState();
            status.Text=saved?"Η διάταξη εφαρμόστηκε.":"Η διάταξη εφαρμόστηκε αλλά δεν αποθηκεύτηκε στο προφίλ.";
            if(saved)dialog.Close();
        };
        remove.Click+=(_,_)=>{
            if(rows.SelectedItem is not NamedReaderLayout15 entry)return;
            if(MessageBox.Show(dialog,"Διαγραφή μόνο της αποθηκευμένης διάταξης «"+entry.Name+"»;","Διάταξη",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(!_viewModel.RemoveNamedLayout15(entry.Name))return;
            Refresh();
            status.Text=SaveNow()?"Η διάταξη διαγράφηκε.":"Η αλλαγή παραμένει στη μνήμη· δεν αποθηκεύτηκε στο προφίλ.";
        };
        Refresh();
        ShowEvidenceDialog15(dialog,("22-named-layouts.png",()=>rows.SelectedIndex=0));
    }
}
