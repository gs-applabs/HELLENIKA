using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Hellenika.Desktop.Wpf.Services;
using TextSearch = Hellenika.Desktop.Wpf.Services.TextSearch;
using Hellenika.Desktop.Wpf.ViewModels;
using Hellenika.Desktop.Wpf.Views;
using System.Windows.Controls.Primitives;
using System.Printing;
namespace Hellenika.Desktop.Wpf;

public partial class MainWindow : Window
{
    private void OpenReleaseUpdates(object sender, RoutedEventArgs e) =>
        MessageBox.Show(this,"Οι ενημερώσεις απενεργοποιούνται στον απομονωμένο κλάδο 1.5 preview. Δεν τροποποιείται η σταθερή εγκατάσταση.","1.5 Preview");

    private readonly LibraryRepository _repository;
    private readonly MainViewModel _viewModel;
    private readonly LocalSpeech _speech=new();
    private readonly CancellationTokenSource _closed=new();
    private string _selectedWord="";
    private TextBox? _selectionReader;
    private int _selectionStart;
    private string _selectionQuote="";
    private bool _focused;
    private bool _syncing;
    private bool _distractionFree;
    private Visibility _oldTocVisibility;
    private Visibility _oldSideVisibility;
    private readonly System.Windows.Threading.DispatcherTimer _autosave=new(){Interval=TimeSpan.FromSeconds(2)};
    private GridLength _navigationWidth=new(222);
    private GridLength[]? _previousWidths;
    public MainWindow()
    {
        InitializeComponent();
        var resourceStream=OverlayResources.OpenLibrary();
        _repository=new LibraryRepository(resourceStream);
        _viewModel=new MainViewModel(_repository);
        DataContext=_viewModel;
        ThemeManager.Apply(ThemeManager.Load());
        ThemeButton.Content=ThemeManager.Label;
        ReaderPaper15.SelectedIndex=ThemeManager.ReaderPaperMode;
        SizeChanged+=(_,e)=>UpdateHeader15(e.NewSize.Width);
        Loaded+=(_,_)=>UpdateHeader15(ActualWidth);
        SourceInitialized+=(_,_)=>ThemeManager.ApplyTitleBar(this);
        LeftReader.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(ReaderScroll_OnChanged));
        RightReader.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(ReaderScroll_OnChanged));
        ThirdReader.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(ReaderScroll_OnChanged));
        ReaderTypography_OnChanged(this,new SelectionChangedEventArgs(Selector.SelectionChangedEvent,new List<object>(),new List<object>()));
        _viewModel.PropertyChanged+=(_,args)=>{if(args.PropertyName==nameof(MainViewModel.TocSelectedIndex)||args.PropertyName==nameof(MainViewModel.SelectedWork))_speech.Stop();};
        _viewModel.FindHit+=ShowFindHit;
        _autosave.Tick+=(_,_)=>SaveNow();
        _autosave.Start();
        Closing+=(_,args)=>
        {
            if(SaveNow())return;
            args.Cancel=MessageBox.Show(this,_viewModel.StateWarning+"\n\nΝα κλείσει η εφαρμογή χωρίς να αποθηκευτούν οι αλλαγές;",
                "Μη αποθηκευμένες αλλαγές",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes;
        };
        ContentRendered+=(_,_)=>
        {
            if(_viewModel.LoadWarning.Length>0)
                MessageBox.Show(this,_viewModel.LoadWarning,"Σημειώσεις και ρυθμίσεις",MessageBoxButton.OK,MessageBoxImage.Warning);
            CheckLibraryFile();
        };
        Closed+=(_,_)=>{_closed.Cancel();_autosave.Stop();_speech.Dispose();_repository.Dispose();};
    }
    internal bool SaveNow()=>_viewModel.PersistState();
    /// <summary>Installed releases compare the library with its audited hash, without delaying the start.</summary>
    private async void CheckLibraryFile()
    {
        if(!DataIntegrity.Enforced||ProfilePaths.IsTest||OverlayResources.IsOverlayAvailable)return;
        bool intact;
        try
        {
            intact=await Task.Run(()=>{using var library=OverlayResources.OpenLibrary();return DataIntegrity.Matches(library,DataIntegrity.CorpusSha256);});
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {FailureReport.Log("library check",ex);intact=false;}
        if(intact||_closed.IsCancellationRequested)return;
        MessageBox.Show(this,"Το αρχείο της βιβλιοθήκης διαφέρει από την ελεγμένη έκδοση. Τα κείμενα μπορεί να είναι κατεστραμμένα ή αλλαγμένα. Εγκαταστήστε ξανά την εφαρμογή· οι σημειώσεις σας δεν επηρεάζονται.",
            "Έλεγχος ακεραιότητας",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    /// <summary>Smoke check: the height left for the text when the window is as small as it can be.</summary>
    internal void VerifyApp15Chrome()
    {
        double width=ActualWidth;int paper=ThemeManager.ReaderPaperMode;bool reduced=App15IconMotion.UserReduced;
        try
        {
            UpdateHeader15(1600);if(Grid.GetRow(HeaderActions15)!=0||Grid.GetColumn(HeaderActions15)!=1)throw new InvalidOperationException("Wide header");
            UpdateHeader15(960);if(Grid.GetRow(HeaderActions15)!=(_focused?0:2)||Grid.GetColumnSpan(HeaderActions15)!=(_focused?1:2))throw new InvalidOperationException("Compact header");
            ThemeManager.SetReaderPaper(3);if(ThemeManager.ReaderPaperMode!=3)throw new InvalidOperationException("Independent reader paper");
            var colors=ThemeManager.ReaderColors(ThemeManager.Current,3);if(ThemeManager.Contrast(colors.Paper,colors.Ink)<4.5)throw new InvalidOperationException("Reader contrast");
            ThemeManager.SetReducedMotion(true);if(!App15IconMotion.UserReduced)throw new InvalidOperationException("Reduced motion");
        }
        finally{ThemeManager.SetReaderPaper(paper);ThemeManager.SetReducedMotion(reduced);UpdateHeader15(width);}
    }
    internal double ReaderHeightAtMinimumSize()
    {
        Width=MinWidth;Height=MinHeight;
        if(!_focused)ToggleReaderFocus();
        _viewModel.SetTripleCommand.Execute(null);
        UpdateHeader15(MinWidth);
        UpdateLayout();
        var frame=new System.Windows.Threading.DispatcherFrame();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        UpdateLayout();
        if(!LeftReader.IsVisible||!RightReader.IsVisible||!ThirdReader.IsVisible||
            new[]{LeftReader,RightReader,ThirdReader}.Any(r=>r.ActualWidth<45||r.ActualHeight<180))
            throw new InvalidOperationException($"Triple reader pane clipped at minimum window size; window={ActualWidth:F1}x{ActualHeight:F1}; header={ShellHeader.ActualHeight:F1}; panes={string.Join(", ",new[]{LeftReader,RightReader,ThirdReader}.Select(r=>$"{r.ActualWidth:F1}x{r.ActualHeight:F1}"))}");
        return LeftReader.ActualHeight;
    }
    private void ShowFindHit(int pane,int start,int length)
    {
        // After the new section's text is in place, which also scrolls it back to the top.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>
        {
            TextBox[] readers=[LeftReader,RightReader,ThirdReader];
            if(pane>=readers.Length||start+length>readers[pane].Text.Length)return;
            foreach(var other in readers)other.SelectionLength=0;
            var box=readers[pane];
            // WPF draws the highlight of a text box only once it has had the keyboard.
            var focused=Keyboard.FocusedElement;
            box.Focus();
            box.Select(start,length);
            box.UpdateLayout();
            int line=box.GetLineIndexFromCharacterIndex(start);
            if(line>=0)box.ScrollToLine(line);
            // Back to the search box or button, so Enter goes to the next match.
            focused?.Focus();
        }));
    }
    private void SidePanel_OnClick(object sender,RoutedEventArgs e)=>SidePanel.Visibility=SidePanel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    private void Typography_OnClick(object sender,RoutedEventArgs e)=>TypographyPopup.IsOpen=!TypographyPopup.IsOpen;
    private void ToolsMenu_OnClick(object sender,RoutedEventArgs e)
    {
        var menu=ToolsButton.ContextMenu;
        if(menu==null)return;
        foreach(var item in menu.Items.OfType<MenuItem>())
        {
            if(item.Icon!=null)continue;
            string header=item.Header?.ToString()??"";
            bool sound=header.Contains("Εκφώνηση",StringComparison.OrdinalIgnoreCase),stop=header.Contains("Διακοπή",StringComparison.OrdinalIgnoreCase);
            string geometry=sound?"M3,9 H7 L12,4 V20 L7,15 H3 Z M16,8 Q21,12 16,16":stop?"M5,5 H19 V19 H5 Z":"M5,3 H15 L19,7 V21 H5 Z M15,3 V8 H19 M8,12 H16 M8,16 H16";
            item.Icon=App15IconMotion.CreateGlyph(sound?"Sound":stop?"Stop":"Document",geometry,"AccentBrush");
        }
        RelatedWorkItem.IsEnabled=_viewModel.HasRelatedWork;
        menu.PlacementTarget=ToolsButton;
        menu.Placement=PlacementMode.Bottom;
        menu.IsOpen=true;
    }
    private void UpdateHeader15(double width)
    {
        bool compact=width<1180, compactReader=compact&&_focused;
        bool stacked=compact&&!_focused;
        Grid.SetColumnSpan(HeaderBrand15,stacked?2:1);
        Grid.SetRow(HeaderActions15,stacked?2:0);Grid.SetColumn(HeaderActions15,stacked?0:1);Grid.SetColumnSpan(HeaderActions15,stacked?2:1);
        HeaderActions15.HorizontalAlignment=stacked?HorizontalAlignment.Left:HorizontalAlignment.Right;
        HeaderActions15.Margin=stacked?new Thickness(0,5,0,0):new Thickness(0);
        HeaderGrid15.Margin=compactReader?new Thickness(14,4,14,4):new Thickness(14,10,14,10);
        HeaderBrandText15.Visibility=compactReader?Visibility.Collapsed:Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetName(HeaderBrand15,"Ελληνική Γραμματεία");
        HeaderSearch15.Margin=compactReader?new Thickness(0,3,0,0):new Thickness(0,8,0,0);
        SearchBox.Height=compactReader?34:42;
        ReaderFrame15.Margin=compactReader?new Thickness(10,2,10,2):new Thickness(10,6,10,8);
        ReaderPaperFrame15.Margin=compactReader?new Thickness(12,4):new Thickness(12,8);
        ReaderToolsScroll15.HorizontalScrollBarVisibility=ReaderActionsScroll15.HorizontalScrollBarVisibility=compactReader?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
        if(!compactReader){ReaderToolsScroll15.ScrollToHorizontalOffset(0);ReaderActionsScroll15.ScrollToHorizontalOffset(0);}
    }
    private void ReaderPaper15_OnChanged(object sender,SelectionChangedEventArgs e)
    {
        if(IsLoaded&&ReaderPaper15.SelectedIndex>=0)ThemeManager.SetReaderPaper(ReaderPaper15.SelectedIndex);
    }
    private void StartupSettings15_OnClick(object sender,RoutedEventArgs e)=>StartupPresentation15.ShowSettings(this);
    private void ThemeButton_OnClick(object sender,RoutedEventArgs e)
    {
        var menu=new ContextMenu{PlacementTarget=ThemeButton,Placement=PlacementMode.Bottom};
        foreach(var mode in Enum.GetValues<Services.ThemeMode>())
        {
            var palette=ThemeManager.Palette(mode);
            var swatches=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(var color in new[]{palette.Panel,palette.Reader,palette.AccentFill})
                swatches.Children.Add(new Border{Width=12,Height=16,CornerRadius=new CornerRadius(2),Margin=new Thickness(1,0,1,0),Background=new SolidColorBrush(color),BorderBrush=SystemColors.ControlDarkBrush,BorderThickness=new Thickness(1)});
            var item=new MenuItem{Header=ThemeManager.NameOf(mode),IsChecked=mode==ThemeManager.Current,Icon=swatches};
            item.Click+=(_,_)=>SelectTheme(mode);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var reduced=new MenuItem{Header="Μειωμένη κίνηση",IsCheckable=true,IsChecked=App15IconMotion.UserReduced};
        reduced.Click+=(_,_)=>ThemeManager.SetReducedMotion(reduced.IsChecked);menu.Items.Add(reduced);
        menu.IsOpen=true;
    }
    private void SelectTheme(Services.ThemeMode mode)
    {
        ThemeManager.Apply(mode);ThemeButton.Content=ThemeManager.Label;
        foreach(Window window in Application.Current.Windows)ThemeManager.ApplyTitleBar(window);
    }
    private void FindAll15_OnClick(object sender,RoutedEventArgs e)
    {
        var query=_viewModel.FindText.Trim();
        if(query.Length==0){FindBox.Focus();return;}
        var rows=_viewModel.FindAllInWork(query);
        var panel=new DockPanel{Margin=new Thickness(16)};
        var caption=new TextBlock{Text=$"{rows.Count} ευρήματα ανά ενότητα και γλώσσα · όριο 300",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
        DockPanel.SetDock(caption,Dock.Top);panel.Children.Add(caption);
        var open=new Button{IsDefault=true,IsEnabled=false};
        App15IconMotion.SetButtonCaption(open,"Μετάβαση στην ενότητα","Next","M9,4 L17,12 L9,20","AccentBrush");
        DockPanel.SetDock(open,Dock.Bottom);panel.Children.Add(open);
        var toolbar=new WrapPanel{Margin=new Thickness(0,0,0,8)};
        var language=new ComboBox{MinWidth=150,ItemsSource=new[]{"Όλες οι γλώσσες","Αρχαίο","Νέα ελληνικά","English","Τίτλος"},SelectedIndex=0};
        var filter=new TextBox{MinWidth=180,MaxLength=150,Margin=new Thickness(8,0,0,0)};
        System.Windows.Automation.AutomationProperties.SetName(language,"Γλώσσα αποτελεσμάτων");
        System.Windows.Automation.AutomationProperties.SetName(filter,"Φίλτρο αποτελεσμάτων");
        toolbar.Children.Add(language);toolbar.Children.Add(filter);
        DockPanel.SetDock(toolbar,Dock.Top);panel.Children.Add(toolbar);
        var list=new ListBox{ItemsSource=rows,DisplayMemberPath="Caption",HorizontalContentAlignment=HorizontalAlignment.Stretch};
        void RefreshResults()
        {
            string q=ReferenceTools.Normalize(filter.Text);
            var filtered=rows.Where(r=>(language.SelectedIndex<=0||Equals(language.SelectedItem,r.Language))&&ReferenceTools.Normalize(r.Caption).Contains(q,StringComparison.Ordinal)).ToArray();
            list.ItemsSource=filtered;caption.Text=$"{filtered.Length}/{rows.Count} ευρήματα · όριο 300";
        }
        language.SelectionChanged+=(_,_)=>RefreshResults();filter.TextChanged+=(_,_)=>RefreshResults();
        System.Windows.Automation.AutomationProperties.SetName(list,"Ευρήματα εντός έργου");panel.Children.Add(list);
        var dialog=new Window{Owner=this,Title="Αποτελέσματα στο έργο",Width=850,Height=510,MinWidth=420,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};
        dialog.SetResourceReference(BackgroundProperty,"ShellBrush");dialog.SetResourceReference(ForegroundProperty,"ForegroundBrush");
        void Go(){if(list.SelectedItem is MainViewModel.ReaderSearchResult hit){dialog.Close();_viewModel.TocSelectedIndex=hit.SectionIndex;}}
        list.SelectionChanged+=(_,_)=>open.IsEnabled=list.SelectedItem is MainViewModel.ReaderSearchResult;
        open.Click+=(_,_)=>Go();list.MouseDoubleClick+=(_,_)=>Go();
        list.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Go();args.Handled=true;}};
        filter.KeyDown+=(_,args)=>{if(args.Key==Key.Down&&list.Items.Count>0){list.SelectedIndex=0;list.Focus();args.Handled=true;}};
        dialog.ShowDialog();
    }
    private void WorkDetails15_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.SelectedWork is not { } work)return;
        var panel=new StackPanel{Margin=new Thickness(22)};
        void Add(string text,double size=14,bool heading=false)
        {
            if(string.IsNullOrWhiteSpace(text))return;
            var line=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Margin=new Thickness(0,0,0,10)};
            if(heading){line.FontFamily=new FontFamily("Georgia");line.FontWeight=FontWeights.SemiBold;}
            line.SetResourceReference(TextBlock.ForegroundProperty,"ForegroundBrush");panel.Children.Add(line);
        }
        Add(work.Title,26,true);Add(work.AuthorName,19,true);Add(_viewModel.SelectedAuthorMeta);Add(_viewModel.SelectedWorkMeta);
        var author=new Button{HorizontalAlignment=HorizontalAlignment.Left};
        App15IconMotion.SetButtonCaption(author,"Όλα τα έργα του συγγραφέα","Authors","M12,12 A4,4 0 1 0 12,4 A4,4 0 1 0 12,12 M4,21 V19 Q4,14 12,14 Q20,14 20,19 V21","AccentBrush");
        var dialog=new Window{Owner=this,Title="Στοιχεία έργου",Width=640,Height=580,MinWidth=420,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        dialog.SetResourceReference(BackgroundProperty,"ShellBrush");dialog.SetResourceReference(ForegroundProperty,"ForegroundBrush");
        author.Click+=(_,_)=>{dialog.Close();_viewModel.BrowseAuthor(work.AuthorId);};panel.Children.Add(author);
        Add("Σύνοψη",18,true);Add(_viewModel.BackcoverText);Add("Πηγές και άδειες",18,true);Add(_viewModel.SourcesText);
        var works=_repository.Works.Where(w=>w.AuthorId==work.AuthorId).OrderBy(w=>GreekAlphabet.SortKey(w.Title),StringComparer.CurrentCulture).ToArray();
        Add($"Κατάλογος συγγραφέα · {works.Length} έργα",18,true);
        var related=new ListBox{ItemsSource=works,DisplayMemberPath="Title",MaxHeight=220,SelectedItem=work};
        System.Windows.Automation.AutomationProperties.SetName(related,"Έργα συγγραφέα");
        void OpenRelated(){if(related.SelectedItem is Models.WorkRecord item){dialog.Close();_viewModel.SelectedWork=item;_viewModel.OpenCurrentTab();}}
        related.MouseDoubleClick+=(_,_)=>OpenRelated();related.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){OpenRelated();args.Handled=true;}};
        panel.Children.Add(related);
        dialog.ShowDialog();
    }
    private void RecentWorks15_OnClick(object sender,RoutedEventArgs e)
    {
        var list=new ListBox{ItemsSource=_viewModel.RecentWorks15,DisplayMemberPath="Title",Margin=new Thickness(10)};
        System.Windows.Automation.AutomationProperties.SetName(list,"Πρόσφατα ανοιγμένα έργα");
        var panel=new DockPanel{Margin=new Thickness(12)};
        var note=new TextBlock{Text=list.Items.Count==0?"Δεν υπάρχουν ακόμη πρόσφατα ανοιγμένα έργα.":"Επιλέξτε έργο για συνέχεια από την αποθηκευμένη ενότητα.",TextWrapping=TextWrapping.Wrap};
        DockPanel.SetDock(note,Dock.Top);panel.Children.Add(note);panel.Children.Add(list);
        var dialog=ReferenceWindow("Πρόσφατη ανάγνωση",panel,620,450);
        void Go(){if(list.SelectedItem is Models.WorkRecord w){dialog.Close();_viewModel.SelectedWork=w;if(!_focused)ToggleReaderFocus();else _viewModel.OpenCurrentTab();}}
        list.MouseDoubleClick+=(_,_)=>Go();list.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Go();args.Handled=true;}};
        dialog.ShowDialog();
    }
    private async void SearchLibrary15_OnClick(object sender,RoutedEventArgs e)
    {
        var query=SearchBox.Text.Trim();if(query.Length==0){SearchBox.Focus();return;}if(query.Length>250){MessageBox.Show(this,"Μέγιστο μήκος αναζήτησης: 250 χαρακτήρες.");return;}
        bool wordMode=Equals((sender as FrameworkElement)?.Tag,"word");
        if(wordMode&&!App15WordIndex.IsWord(query)){MessageBox.Show(this,"Για ακριβή λέξη εισαγάγετε μία μόνο λέξη. Για φράσεις χρησιμοποιήστε το πλήρες κείμενο.");return;}
        var rows=new ListBox{DisplayMemberPath="Caption",Margin=new Thickness(4)};
        var panel=new DockPanel{Margin=new Thickness(12)};
        var status=new TextBlock{Text="Αναζήτηση πλήρους κειμένου…",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};
        var progress=new ProgressBar{Minimum=0,Maximum=1,Height=7,Margin=new Thickness(4)};
        System.Windows.Automation.AutomationProperties.SetName(rows,"Αποτελέσματα αναζήτησης πλήρους κειμένου");
        System.Windows.Automation.AutomationProperties.SetName(progress,"Πρόοδος αναζήτησης βιβλιοθήκης");
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        var cancel=new Button{Content="Διακοπή αναζήτησης",Margin=new Thickness(4)};
        var top=new StackPanel();top.Children.Add(status);top.Children.Add(progress);top.Children.Add(cancel);DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);panel.Children.Add(rows);
        var dialog=ReferenceWindow(wordMode?"Ακριβής λέξη · όλη η βιβλιοθήκη":"Αναζήτηση σε όλη τη βιβλιοθήκη",panel,860,560);
        var stop=CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);bool closed=false;
        dialog.Closed+=(_,_)=>{closed=true;stop.Cancel();};cancel.Click+=(_,_)=>stop.Cancel();
        void Go()
        {
            if(rows.SelectedItem is not LibraryHit15 hit)return;
            try
            {
                var works=_repository.Works.Where(w=>w.Id==hit.WorkId).Take(2).ToArray();
                if(works.Length!=1){status.Text="Το έργο λείπει ή έχει διπλό αναγνωριστικό. Δεν άλλαξε η ανάγνωση.";return;}
                var w=works[0];
                // Resolve against the live book before changing the current reading session.
                var book=ReferenceEquals(w,_viewModel.SelectedWork)?_viewModel.CurrentBook:_repository.ReadBook(w);
                var matches=book?.Sections.Select((s,i)=>(s,i)).Where(x=>!string.IsNullOrWhiteSpace(hit.SectionRef)&&x.s.Ref==hit.SectionRef).Take(2).ToArray();
                if(matches==null||matches.Length!=1){status.Text="Το χωρίο λείπει ή έχει διπλή αναφορά. Δεν άλλαξε η ανάγνωση.";return;}
                _viewModel.SelectedWork=w;
                int index=matches[0].i;
                if(index>=_viewModel.TableOfContents.Count||_viewModel.TableOfContents[index].Ref!=hit.SectionRef)
                {status.Text="Η έκδοση άλλαξε. Επαναλάβετε την αναζήτηση.";return;}
                _viewModel.TocSelectedIndex=index;
                if(!_focused)ToggleReaderFocus();else _viewModel.OpenCurrentTab();
                dialog.Close();
            }
            catch(Exception ex){status.Text="Αδυναμία μετάβασης στο χωρίο: "+ex.Message;}
        }
        rows.MouseDoubleClick+=(_,_)=>Go();rows.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Go();args.Handled=true;}};
        var report=new Progress<(int Done,int Total)>(v=>{if(!closed){progress.Value=v.Total==0?0:(double)v.Done/v.Total;status.Text=$"Ελέγχθηκαν {v.Done:N0}/{v.Total:N0} έργα";}});
        dialog.Show();
        try
        {
            var result=await Task.Run(()=>{
                using var source=OverlayResources.OpenLibrary();
                // Exact archive plus compiled resource identity covers the embedded translation overlay.
                string revision=App15DiskTextIndex.Fingerprint(source,stop.Token)+":"+typeof(LibraryRepository).Module.ModuleVersionId;
                source.Position=0;
                using var repo=new LibraryRepository(source);
                var index=new App15DiskTextIndex(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Hellenika-1.5-preview","SearchIndex"));
                var hits=new App15TopResults<LibraryHit15>(300);int done=0,failed=0,cached=0;
                foreach(var work in repo.Works.OrderByDescending(w=>GreekAlphabet.HasAll(w.SearchKey,GreekAlphabet.Words(query))))
                {
                    stop.Token.ThrowIfCancellationRequested();
                    try
                    {
                        string key=revision+":"+work.Id+":"+work.Bundle;
                        var sections=index.Read<IndexedSection15[]>(key);
                        if(sections!=null&&sections.All(s=>s!=null&&s.Ref!=null&&s.Label!=null&&s.Ancient!=null&&s.Modern!=null&&s.English!=null))cached++;
                        else
                        {
                            sections=repo.ReadBook(work).Sections.Select(s=>new IndexedSection15(s.Ref,s.Label,s.Ancient,s.Modern,s.English)).ToArray();
                            stop.Token.ThrowIfCancellationRequested();index.Write(key,sections);
                        }
                        bool title=TextSearch.Find(work.Title,query,0,out _)>=0,author=TextSearch.Find(work.AuthorName,query,0,out _)>=0;
                        Dictionary<string,int[]>? postings=null;
                        if(wordMode)
                        {
                            string wordKey="word-v1:"+App15WordIndex.Revision+":"+key;
                            postings=index.Read<Dictionary<string,int[]>>(wordKey);
                            if(postings==null||!App15WordIndex.Valid(postings,sections.Length))
                            {
                                postings=App15WordIndex.Build(sections.Select(s=>new[]{s.Ancient,s.Modern,s.English}),stop.Token);
                                if(postings!=null){stop.Token.ThrowIfCancellationRequested();index.Write(wordKey,postings);}
                            }
                        }
                        foreach(int i in wordMode?App15WordIndex.Candidates(postings,query,sections.Length):Enumerable.Range(0,sections.Length))
                        {
                            stop.Token.ThrowIfCancellationRequested();var s=sections[i];
                            LibraryHit15? best=null;int bestScore=-1;
                            foreach(var pair in new[]{("Αρχαίο",s.Ancient),("Νέα ελληνικά",s.Modern),("English",s.English)})
                            {
                                int len;int at=wordMode?App15WordIndex.Find(pair.Item2,query,out len):TextSearch.Find(pair.Item2,query,0,out len);if(at<0||len<=0)continue;
                                int score=App15SearchRanking.Score(pair.Item2,at,len,title,author,TextSearch.Find(s.Label,query,0,out _)>=0);
                                if(score<=bestScore)continue;
                                int start=Math.Max(0,at-35),end=Math.Min(pair.Item2.Length,at+Math.Max(len,80));
                                best=new LibraryHit15(work.Id,s.Ref,$"{work.Title} · {s.Label} · {pair.Item1} — {pair.Item2[start..end]}");bestScore=score;
                            }
                            if(best!=null)hits.Add(best,bestScore);
                        }
                    }
                    catch(Exception ex) when(ex is IOException or System.Text.Json.JsonException){failed++;}
                    ((IProgress<(int Done,int Total)>)report).Report((++done,repo.Works.Count));
                }
                return (Hits:hits.Ranked(),Matches:hits.Total,Done:done,Total:repo.Works.Count,Failed:failed,Cached:cached);
            },stop.Token);
            if(!closed){rows.ItemsSource=result.Hits;status.Text=$"{result.Hits.Length}/{result.Matches} ευρήματα κατά συνάφεια · {result.Done}/{result.Total} έργα ελέγχθηκαν · {result.Failed} σφάλματα · {result.Cached} από ευρετήριο · όριο 300";cancel.IsEnabled=false;}
        }
        catch(OperationCanceledException){if(!closed)status.Text="Η αναζήτηση ακυρώθηκε.";}
        catch(Exception ex){if(!closed)status.Text="Αποτυχία αναζήτησης: "+ex.Message;}
        finally{if(!closed)cancel.IsEnabled=false;}
        // Keep the CTS valid until the window closes, even after search completion.
        if(closed)stop.Dispose();else dialog.Closed+=(_,_)=>stop.Dispose();
    }
    internal sealed record IndexedSection15(string Ref,string Label,string Ancient,string Modern,string English);
    private sealed record LibraryHit15(string WorkId,string SectionRef,string Caption);
    private void ExpandReader_OnClick(object sender,RoutedEventArgs e)=>ToggleReaderFocus();
    private void ToggleNavigation_OnClick(object sender,RoutedEventArgs e)
    {
        if(_focused)return;
        bool hide=NavColumn.Width.Value>0;
        if(hide)_navigationWidth=NavColumn.Width;
        NavColumn.Width=hide?new GridLength(0):_navigationWidth;
        LeftSplitterColumn.Width=new GridLength(hide?0:6);
        NavigationPanel.Visibility=hide?Visibility.Collapsed:Visibility.Visible;
    }
    private void ToggleToc_OnClick(object sender,RoutedEventArgs e)=>TocPanel.Visibility=TocPanel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    private void ReaderScroll_OnChanged(object sender,ScrollChangedEventArgs e)
    {
        if(_syncing || SyncScroll.IsChecked!=true || e.VerticalChange==0 || !RightReader.IsVisible || !_focused)return;
        if(sender is not TextBox source || e.OriginalSource is not ScrollViewer scroll)return;
        if(scroll.ScrollableHeight<=0 || !source.IsVisible)return;
        double fraction=Math.Clamp(scroll.VerticalOffset/scroll.ScrollableHeight,0,1);
        _syncing=true;
        try
        {
            foreach(var target in new[]{LeftReader,RightReader,ThirdReader})
            {
                if(ReferenceEquals(target,source)||!target.IsVisible)continue;
                double offset=fraction*Math.Max(0,target.ExtentHeight-target.ViewportHeight);
                if(Math.Abs(target.VerticalOffset-offset)>=2)target.ScrollToVerticalOffset(offset);
            }
        }
        finally{Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>_syncing=false));}
    }
    private void LibrarySelection_OnChanged(object sender,SelectionChangedEventArgs e)
    {
        if(_viewModel==null || _focused || sender is not ListBox list || !list.IsVisible)return;
        if(e.AddedItems.Count>0 && e.AddedItems[0] is Hellenika.Desktop.Wpf.Models.WorkRecord work)
            _viewModel.SelectedWork=work;
    }
    private void ReaderTab_OnChanged(object sender,SelectionChangedEventArgs e)
    {
        if(_viewModel==null || !_focused || e.AddedItems.Count==0)return;
        if(e.AddedItems[0] is Hellenika.Desktop.Wpf.Models.WorkRecord work && !ReferenceEquals(_viewModel.SelectedWork,work))
            _viewModel.ActiveTab=work;
    }
    private void Speak_OnClick(object sender,RoutedEventArgs e)
    {
        string lang=(sender as FrameworkElement)?.Tag as string??"el";
        try{_speech.Speak(_viewModel.SpeechText(lang=="en"),lang);}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"Εκφώνηση",MessageBoxButton.OK,MessageBoxImage.Information);}
    }
    private void StopSpeech_OnClick(object sender,RoutedEventArgs e)=>_speech.Stop();
    private void ReaderSelection_OnChanged(object sender,RoutedEventArgs e)
    {
        if(sender is not TextBox box||!box.IsVisible)return;
        if(box.SelectionLength>0)
        {
            _selectionReader=box;_selectionStart=box.SelectionStart;_selectionQuote=box.SelectedText;
            _selectedWord=box.SelectedText.Trim() is {Length:>0 and <=100} text?text:"";
        }
    }
    private Window ReferenceWindow(string title,object content,double width=720,double height=560)
    {
        var window=new Window
        {
            Title=title,Owner=this,Width=width,Height=height,MinWidth=420,MinHeight=320,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=content,
            Background=(Brush)FindResource("ShellBrush"),Foreground=(Brush)FindResource("ForegroundBrush")
        };
        window.SourceInitialized+=(_,_)=>ThemeManager.ApplyTitleBar(window);
        return window;
    }
    private void ParagraphComparison_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.CurrentSection is not { } section)return;
        var comparison=ParagraphComparison.Create(section);
        var panel=new StackPanel{Margin=new Thickness(16)};
        panel.Children.Add(new TextBlock{Text=comparison.CanPair?
            "Προσωρινή αντιπαραβολή EL/EN ανά σειρά παραγράφου. Η αγγλική απόδοση προέρχεται από τη νεοελληνική· απαιτείται φιλολογική επαλήθευση.":
            "Δεν υπάρχει επαρκής τεκμηρίωση αντιστοίχισης παραγράφων. Τα κείμενα εμφανίζονται χωριστά στην ίδια ενότητα.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
        var original=new Expander{Header="Αρχαίο πρωτότυπο · πλήρης ενότητα",Content=new TextBlock{Text=section.Ancient,TextWrapping=TextWrapping.Wrap,FontFamily=new FontFamily("Georgia"),FontSize=18},Margin=new Thickness(0,0,0,12)};
        panel.Children.Add(original);
        void AddRow(string left,string right,int number)
        {
            var row=new Grid{Margin=new Thickness(0,0,0,12)};
            row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition());
            var el=new TextBlock{Text=left,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8),FontFamily=new FontFamily("Georgia"),FontSize=18};
            var en=new TextBlock{Text=right,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8),FontFamily=new FontFamily("Georgia"),FontSize=18};
            Grid.SetColumn(en,1);row.Children.Add(el);row.Children.Add(en);
            if(number>0)panel.Children.Add(new TextBlock{Text=$"§ {number}",Foreground=(Brush)FindResource("MutedBrush")});
            panel.Children.Add(row);panel.Children.Add(new Separator());
        }
        AddRow("ΝΕΑ ΕΛΛΗΝΙΚΑ","ENGLISH",0);
        if(comparison.CanPair)
            for(int i=0;i<comparison.Modern.Count;i++)AddRow(comparison.Modern[i],comparison.English[i],i+1);
        else AddRow(string.IsNullOrWhiteSpace(section.Modern)?"[Δεν διατίθεται απόδοση]":section.Modern,
            string.IsNullOrWhiteSpace(section.English)?"[Translation unavailable]":section.English,0);
        ReferenceWindow("Αντιπαραβολή παραγράφων",new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},1100,780).ShowDialog();
    }
    private string ReaderLanguage(TextBox reader)
    {
        if(ReferenceEquals(reader,ThirdReader))return "en";
        if(ReferenceEquals(reader,RightReader))return _viewModel.ReaderMode=="Παράλληλα · English"?"en":"el";
        return _viewModel.ReaderMode switch{"Νέα ελληνικά"=>"el","English"=>"en",_=>"grc"};
    }
    private void Highlights_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.CurrentSection==null)return;
        string[] languages=["grc","el","en"];
        string[] colors=["#F7E39C","#B9E3CA","#BFDDF5","#E9C6E5"];
        var layout=new DockPanel{Margin=new Thickness(16)};
        var tools=new StackPanel();DockPanel.SetDock(tools,Dock.Top);layout.Children.Add(tools);
        var note=new TextBlock{Text="Επιλέξτε χωρίο στο αναγνωστήριο πριν ανοίξετε τις επισημάνσεις. Οι αποθηκευμένες επισημάνσεις παραμένουν τοπικά, με έλεγχο ακεραιότητας του κειμένου.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
        tools.Children.Add(note);
        var chooser=new ComboBox{ItemsSource=new[]{"Κίτρινο","Πράσινο","Γαλάζιο","Μωβ"},SelectedIndex=0,Width=130,Margin=new Thickness(3)};
        var save=new Button{Content="Αποθήκευση επιλογής",IsEnabled=_selectionReader!=null&&!string.IsNullOrWhiteSpace(_selectionQuote)};
        var remove=new Button{Content="Διαγραφή επιλεγμένης επισήμανσης"};
        var bar=new WrapPanel();bar.Children.Add(chooser);bar.Children.Add(save);bar.Children.Add(remove);tools.Children.Add(bar);
        var list=new ListBox{MaxHeight=150,DisplayMemberPath="Caption",Margin=new Thickness(0,8,0,8)};
        tools.Children.Add(list);
        var languageBox=new ComboBox{ItemsSource=new[]{"Αρχαία","Νέα ελληνικά","English"},SelectedIndex=0,Width=180,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(3)};
        if(_selectionReader!=null)languageBox.SelectedIndex=Array.IndexOf(languages,ReaderLanguage(_selectionReader));
        tools.Children.Add(languageBox);
        var document=new FlowDocumentScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,IsToolBarVisible=false};
        layout.Children.Add(document);
        var dialog=ReferenceWindow("Χρωματικές επισημάνσεις",layout,820,650);
        void Render()
        {
            string language=languages[Math.Max(0,languageBox.SelectedIndex)];
            string content=_viewModel.TextForLanguage(language);
            var all=_viewModel.CurrentHighlights;
            var valid=all.Where(h=>h.Language==language&&AnnotationText.Valid(h,content)).OrderBy(h=>h.Start).ToArray();
            var para=new Paragraph{FontFamily=new FontFamily("Georgia"),FontSize=18,LineHeight=28};
            int cursor=0;
            foreach(var mark in valid)
            {
                if(mark.Start<cursor)continue; // overlapping marks remain in list; first visible range wins
                if(mark.Start>cursor)para.Inlines.Add(new Run(content.Substring(cursor,mark.Start-cursor)));
                var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors.Contains(mark.Color)?mark.Color:colors[0]));
                para.Inlines.Add(new Run(mark.Quote){Background=brush,Foreground=Brushes.Black});
                cursor=mark.Start+mark.Length;
            }
            if(cursor<content.Length)para.Inlines.Add(new Run(content[cursor..]));
            document.Document=new FlowDocument(para){PagePadding=new Thickness(12),Foreground=(Brush)FindResource("ForegroundBrush")};
            list.ItemsSource=all;
            note.Text=all.Any(h=>h.Language==language&&!AnnotationText.Valid(h,content))?
                "Ορισμένες επισημάνσεις αφορούν παλαιότερη έκδοση κειμένου. Διατηρούνται στη λίστα χωρίς λανθασμένη χρωματική εφαρμογή.":
                "Οι επισημάνσεις αποθηκεύονται τοπικά και εμφανίζονται στο παρακάτω κείμενο.";
        }
        save.Click+=(_,_)=>{
            if(_selectionReader==null)return;
            string language=ReaderLanguage(_selectionReader);
            bool ok=_viewModel.AddHighlight(language,_selectionStart,_selectionQuote.Length,_selectionQuote,colors[Math.Max(0,chooser.SelectedIndex)]);
            if(ok){save.IsEnabled=false;languageBox.SelectedIndex=Array.IndexOf(languages,language);Render();}
            else note.Text="Δεν ήταν δυνατή η αντιστοίχιση της επιλογής στο κείμενο.";
        };
        remove.Click+=(_,_)=>{if(list.SelectedItem is ReadingHighlight mark){_viewModel.RemoveHighlight(mark.Id);Render();}};
        languageBox.SelectionChanged+=(_,_)=>Render();
        Render();dialog.ShowDialog();
    }
    private void CopyCitation15_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.SelectedWork is not { } work || _viewModel.CurrentSection is not { } section)return;
        var citation=$"{work.AuthorName}, {work.Title}, {section.Label} (HELLENIKA: {work.Id} / {section.Ref})";
        if(!string.IsNullOrWhiteSpace(_viewModel.SourcesText))citation+=Environment.NewLine+_viewModel.SourcesText;
        try{Clipboard.SetText(citation);MessageBox.Show(this,citation,"Παραπομπή χωρίου");}
        catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show(this,"Το πρόχειρο δεν είναι διαθέσιμο.","Παραπομπή");}
    }
    private void Reference_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.CurrentBook is not { } book)return;
        var layout=new DockPanel{Margin=new Thickness(16)};
        var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        header.Children.Add(new TextBlock{Text=$"Εισαγωγικό γλωσσάρι · {ReferenceTools.Glossary.Length} όροι. Σύντομες επεξηγήσεις, όχι ιστορικό λεξικό. Η συμφραστική αναζήτηση χρησιμοποιεί το πραγματικό αρχαίο κείμενο του ανοιχτού έργου, χωρίς λημματοποίηση.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
        var query=new TextBox{Text=_selectedWord,MaxLength=100};
        var button=new Button();App15IconMotion.SetButtonCaption(button,"Αναζήτηση","Search","M10,10 m-6,0 a6,6 0 1,0 12,0 a6,6 0 1,0 -12,0 M14,14 L21,21","AccentBrush");
        System.Windows.Automation.AutomationProperties.SetName(query,"Όρος γλωσσαρίου ή συμφραστικής αναζήτησης");
        var copyCitation=new Button{Content="Αντιγραφή παραπομπής τρέχοντος χωρίου"};
        copyCitation.Click+=(_,args)=>CopyCitation15_OnClick(copyCitation,args);
        var resultStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(resultStatus,System.Windows.Automation.AutomationLiveSetting.Polite);
        header.Children.Add(query);header.Children.Add(button);header.Children.Add(copyCitation);
        var lexicon=new Button{Content="Λεξικά Perseus / Scaife ATLAS (διαδίκτυο)",ToolTip="Άνοιγμα εξωτερικής λεξικογραφικής πηγής"};
        lexicon.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo("https://atlas.perseus.tufts.edu/dictionaries/"){UseShellExecute=true});}catch(Exception ex){resultStatus.Text=ex.Message;}};
        header.Children.Add(lexicon);
        var offline=new Button{Content="Ιστορικό λεξικό LSJ · τοπική αναζήτηση"};
        offline.Click+=(_,_)=>HistoricalLexicon15(query.Text);
        header.Children.Add(offline);header.Children.Add(resultStatus);
        var tabs=new TabControl();
        var definitions=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var hits=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch,DisplayMemberPath="Caption"};
        var glossaryTemplate=new DataTemplate(typeof(GlossaryEntry));
        var visual=new FrameworkElementFactory(typeof(TextBlock));
        visual.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        var binding=new System.Windows.Data.MultiBinding{StringFormat="{0} — {1}"};
        binding.Bindings.Add(new System.Windows.Data.Binding("Term"));binding.Bindings.Add(new System.Windows.Data.Binding("Meaning"));
        visual.SetBinding(TextBlock.TextProperty,binding);glossaryTemplate.VisualTree=visual;definitions.ItemTemplate=glossaryTemplate;
        tabs.Items.Add(new TabItem{Header="Γλωσσάρι",Content=definitions});
        tabs.Items.Add(new TabItem{Header="Χωρία · διπλό κλικ για μετάβαση",Content=hits});layout.Children.Add(tabs);
        var dialog=ReferenceWindow("Γλωσσάρι και συμφραστική αναζήτηση",layout);
        CancellationTokenSource? activeScan=null;
        dialog.Closed+=(_,_)=>activeScan?.Cancel();
        async void Search()
        {
            activeScan?.Cancel();
            var scan=new CancellationTokenSource();activeScan=scan;
            string term=query.Text;
            var terms=ReferenceTools.Lookup(term).ToArray();
            definitions.ItemsSource=terms;hits.ItemsSource=null;
            resultStatus.Text="Αναζήτηση στο αρχαίο κείμενο…";
            try
            {
                var result=await Task.Run(()=>ReferenceTools.Scan(book,term,250,scan.Token),scan.Token);
                if(scan.IsCancellationRequested||!ReferenceEquals(activeScan,scan))return;
                hits.ItemsSource=result.Hits;
                resultStatus.Text=$"{terms.Length:N0} όροι · {result.Sections:N0} χωρία · {result.Occurrences:N0} εμφανίσεις"+
                    (result.Sections>result.Hits.Count?$" (προβολή {result.Hits.Count:N0})":"")+
                    (string.IsNullOrWhiteSpace(term)?" · εισαγάγετε τύπο λέξης":"");
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(!scan.IsCancellationRequested&&ReferenceEquals(activeScan,scan))resultStatus.Text="Η αναζήτηση απέτυχε: "+ex.Message;}
            finally{if(ReferenceEquals(activeScan,scan))activeScan=null;scan.Dispose();}
        }
        button.Click+=(_,_)=>Search();
        query.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Search();args.Handled=true;}};
        void OpenHit()
        {
            if(hits.SelectedItem is not ConcordanceHit hit)return;
            if(hit.Index<0||hit.Index>=book.Sections.Count||!ReferenceEquals(book,_viewModel.CurrentBook))
            {resultStatus.Text="Το έργο άλλαξε. Ανοίξτε ξανά το γλωσσάρι.";return;}
            string reference=book.Sections[hit.Index].Ref;
            var indices=_viewModel.TableOfContents.Select((section,index)=>(section,index))
                .Where(x=>!string.IsNullOrWhiteSpace(reference)&&x.section.Ref==reference).Take(2).ToArray();
            if(indices.Length!=1){resultStatus.Text="Μη μοναδική ή ελλιπής αναφορά χωρίου. Δεν άλλαξε η θέση ανάγνωσης.";return;}
            _viewModel.TocSelectedIndex=indices[0].index;
            if(!_focused)ToggleReaderFocus();else _viewModel.OpenCurrentTab();
            dialog.Close();
        }
        hits.MouseDoubleClick+=(_,_)=>OpenHit();
        hits.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){OpenHit();args.Handled=true;}};
        System.Windows.Automation.AutomationProperties.SetName(hits,"Χωρία που περιέχουν τον τύπο λέξης");
        System.Windows.Automation.AutomationProperties.SetName(definitions,"Όροι εισαγωγικού γλωσσαρίου");
        definitions.MouseDoubleClick+=(_,_)=>{if(definitions.SelectedItem is GlossaryEntry entry){query.Text=entry.Term;Search();tabs.SelectedIndex=1;}};
        definitions.KeyDown+=(_,args)=>{if(args.Key==Key.Enter&&definitions.SelectedItem is GlossaryEntry entry){query.Text=entry.Term;Search();tabs.SelectedIndex=1;args.Handled=true;}};
        Search();dialog.ShowDialog();
    }
    private void HistoricalLexicon15(string initial)
    {
        var root=new DockPanel{Margin=new Thickness(16)};
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text=App15HistoricalLexicon.Credit,TextWrapping=TextWrapping.Wrap,FontSize=12});
        var query=new TextBox{Text=initial,MaxLength=100,Margin=new Thickness(0,8,0,4)};
        System.Windows.Automation.AutomationProperties.SetName(query,"Λήμμα αρχαίων ελληνικών");top.Children.Add(query);
        var actions=new WrapPanel();top.Children.Add(actions);
        var download=new Button{Content="Λήψη LSJ (~43 MB)"};var import=new Button{Content="Εισαγωγή αρχείου TEI"};var search=new Button{Content="Αναζήτηση offline"};var cancel=new Button{Content="Ακύρωση",IsEnabled=false};
        foreach(var b in new[]{download,import,search,cancel})actions.Children.Add(b);
        App15IconMotion.SetButtonCaption(download,"Λήψη LSJ (~43 MB)","Download","M12,3 V15 M7,10 L12,15 L17,10 M4,17 V21 H20 V17","AccentBrush");
        App15IconMotion.SetButtonCaption(import,"Εισαγωγή αρχείου TEI","Document","M5,3 H15 L19,7 V21 H5 Z M15,3 V8 H19","AccentBrush");
        App15IconMotion.SetButtonCaption(search,"Αναζήτηση offline","Search","M10,3 A7,7 0 1 0 10,17 A7,7 0 1 0 10,3 M15,15 L21,21","AccentBrush");
        App15IconMotion.SetButtonCaption(cancel,"Ακύρωση","Close","M5,5 L19,19 M19,5 L5,19","AccentBrush");
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);top.Children.Add(status);
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        var list=new ListBox{DisplayMemberPath="Caption",Margin=new Thickness(0,0,6,0)};
        var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        System.Windows.Automation.AutomationProperties.SetName(list,"Λήμματα LSJ");System.Windows.Automation.AutomationProperties.SetName(detail,"Πλήρες επιλεγμένο λήμμα");
        Grid.SetColumn(detail,1);grid.Children.Add(list);grid.Children.Add(detail);root.Children.Add(grid);
        var dlg=ReferenceWindow("Ιστορικό λεξικό Liddell–Scott–Jones",root,950,660);
        CancellationTokenSource? active=null;bool closed=false;
        void Idle()
        {
            download.IsEnabled=import.IsEnabled=true;search.IsEnabled=App15HistoricalLexicon.Available;cancel.IsEnabled=false;
        }
        async Task Run(Func<CancellationToken,Task> action)
        {
            if(active!=null)return;
            using var cts=new CancellationTokenSource();active=cts;
            download.IsEnabled=import.IsEnabled=search.IsEnabled=false;cancel.IsEnabled=true;
            try{await action(cts.Token);}
            catch(OperationCanceledException){if(!closed)status.Text="Η εργασία ακυρώθηκε.";}
            catch(Exception ex){if(!closed)status.Text="Αποτυχία: "+ex.Message;}
            finally{active=null;if(!closed)Idle();}
        }
        async Task Install(string? local)
        {
            await Run(async token=>{
                var progress=new Progress<long>(n=>{if(!closed)status.Text=$"Μεταφορά {n/1048576d:F1} MiB…";});
                await App15HistoricalLexicon.InstallAsync(local,progress,token);
                if(!closed)status.Text="Το συγκεκριμένο αρχείο Perseus εγκαταστάθηκε. Η αναζήτηση λειτουργεί χωρίς σύνδεση.";
            });
        }
        async Task Search()
        {
            string term=query.Text;
            await Run(async token=>{
                status.Text="Αναζήτηση στο τοπικό λεξικό…";list.ItemsSource=null;detail.Clear();
                var result=await App15HistoricalLexicon.SearchAsync(term,token);
                if(closed)return;
                list.ItemsSource=result.Entries;
                status.Text=$"{result.Total:N0} λήμματα · εμφανίζονται {result.Entries.Length:N0}. Ακριβής μορφή / πρόθεμα, όχι μορφολογική ανάλυση.";
                if(result.Entries.Length>0)list.SelectedIndex=0;
            });
        }
        download.Click+=async (_,_)=>{if(MessageBox.Show(dlg,"Λήψη του συγκεκριμένου αρχείου LSJ από το PerseusDL/GitHub; Τα δεδομένα μένουν στο τοπικό προφίλ preview.","Λήψη λεξικού",MessageBoxButton.YesNo)==MessageBoxResult.Yes)await Install(null);};
        import.Click+=async (_,_)=>{var file=new OpenFileDialog{Filter="TEI XML (*.xml)|*.xml",CheckFileExists=true};if(file.ShowDialog(dlg)==true)await Install(file.FileName);};
        search.Click+=async (_,_)=>await Search();query.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter&&search.IsEnabled){args.Handled=true;await Search();}};
        cancel.Click+=(_,_)=>active?.Cancel();dlg.Closed+=(_,_)=>{closed=true;active?.Cancel();};
        list.SelectionChanged+=(_,_)=>detail.Text=(list.SelectedItem as App15HistoricalLexicon.Entry)?.Definition??"";
        Idle();status.Text=App15HistoricalLexicon.Available?"Τοπικό αρχείο διαθέσιμο.":"Απαιτείται μία αρχική λήψη ή εισαγωγή του ακριβούς αρχείου.";
        dlg.ShowDialog();
    }
    private void Chronology_OnClick(object sender,RoutedEventArgs e)
    {
        var layout=new DockPanel{Margin=new Thickness(16)};
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        top.Children.Add(new TextBlock{Text="Χρονολόγιο τεκμηριωμένων καταχωρίσεων συγγραφέων. Η κατά προσέγγιση περίοδος δεν είναι ακριβής βιογραφική χρονολογία. "+AuthorPeriod.Source,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
        var filter=new TextBox{Margin=new Thickness(0,0,0,8),MaxLength=100,ToolTip="Συγγραφέας, χρονολόγηση ή σημείωση"};
        System.Windows.Automation.AutomationProperties.SetName(filter,"Φίλτρο χρονολογίου");top.Children.Add(filter);
        var period=new ComboBox{Margin=new Thickness(0,0,0,8)};
        System.Windows.Automation.AutomationProperties.SetName(period,"Περίοδος χρονολογίου");top.Children.Add(period);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);top.Children.Add(status);
        var authors=_viewModel.AllAuthors.ToArray();
        var items=ReferenceTools.Chronology.OrderBy(p=>p.Start)
            .Select(p=>(Period:p,Author:authors.FirstOrDefault(a=>a.Id==p.Id)))
            .Where(x=>x.Author!=null).ToArray();
        static string Century(int year)=>year<0?$"{(-year-1)/100+1}ος αι. π.Χ.":year>0?$"{(year-1)/100+1}ος αι. μ.Χ.":"Άγνωστη περίοδος";
        period.ItemsSource=new[]{"Όλες οι περίοδοι"}.Concat(items.Select(x=>Century(x.Period.Start)).Distinct()).ToArray();period.SelectedIndex=0;
        var known=items.Select(x=>x.Period.Id).ToHashSet(StringComparer.Ordinal);
        var missing=authors.Where(a=>!known.Contains(a.Id)).ToArray();
        var list=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch,DisplayMemberPath="Caption"};
        var unknown=new ListBox{DisplayMemberPath="Caption"};
        System.Windows.Automation.AutomationProperties.SetName(list,"Συγγραφείς με καταγεγραμμένη χρονολόγηση");
        System.Windows.Automation.AutomationProperties.SetName(unknown,"Συγγραφείς χωρίς καταγεγραμμένη χρονολόγηση");
        var tabs=new TabControl();var datedTab=new TabItem{Content=list};var unknownTab=new TabItem{Content=unknown};
        tabs.Items.Add(datedTab);tabs.Items.Add(unknownTab);layout.Children.Add(tabs);
        var dialog=ReferenceWindow("Χρονολόγιο συγγραφέων",layout);
        bool Matches(string value,string[] words){var normalized=ReferenceTools.Normalize(value);return words.All(word=>normalized.Contains(word,StringComparison.Ordinal));}
        void Refresh()
        {
            var words=ReferenceTools.Normalize(filter.Text).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            var chosen=period.SelectedItem as string;
            var dated=items.Where(x=>(period.SelectedIndex<=0||Century(x.Period.Start)==chosen)&&Matches(x.Author!.Name+" "+x.Period.Dates+" "+x.Period.Note,words))
                .Select(x=>new ChronologyRow15(x.Author!.Id,$"{x.Author.Name} · {x.Period.Dates} · {x.Author.WorkCount:N0} έργα · {x.Period.Note}")).ToArray();
            var undated=missing.Where(x=>Matches(x.Name,words)).ToArray();
            list.ItemsSource=dated;unknown.ItemsSource=undated;
            datedTab.Header=$"Χρονολογημένοι ({dated.Length}/{items.Length})";
            unknownTab.Header=$"Χωρίς χρονολόγηση ({undated.Length}/{missing.Length})";
            status.Text=$"{items.Length:N0}/{authors.Length:N0} συγγραφείς με τεκμηριωμένη καταχώριση · {dated.Length:N0} χρονολογημένοι στα αποτελέσματα";
        }
        void Go(string id){if(_focused)ToggleReaderFocus();_viewModel.BrowseAuthor(id);dialog.Close();}
        void OpenDated(){if(list.SelectedItem is ChronologyRow15 row)Go(row.Id);}
        void OpenUnknown(){if(unknown.SelectedItem is Models.AuthorIndexItem author)Go(author.Id);}
        list.MouseDoubleClick+=(_,_)=>OpenDated();list.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){OpenDated();args.Handled=true;}};
        unknown.MouseDoubleClick+=(_,_)=>OpenUnknown();unknown.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){OpenUnknown();args.Handled=true;}};
        filter.TextChanged+=(_,_)=>Refresh();period.SelectionChanged+=(_,_)=>Refresh();Refresh();dialog.ShowDialog();
    }
    private sealed record ChronologyRow15(string Id,string Caption);
    private sealed record AuthorPlace15(string Id,string Place,string Association,string Source,double Latitude,double Longitude);
    private static readonly AuthorPlace15[] AuthorPlaces15=[
        new("hgw","Στάγειρα","Τόπος γέννησης Αριστοτέλη","https://plato.stanford.edu/entries/aristotle/",40.59,23.79),
        new("hgw","Αθήνα","Σπουδές στην Ακαδημία","https://plato.stanford.edu/entries/aristotle/",37.98,23.73),
        new("hgw","Άσσος","Περίοδος φιλοσοφικής δραστηριότητας","https://plato.stanford.edu/entries/aristotle/",39.49,26.34),
        new("hgw","Λέσβος","Περίοδος έρευνας και διδασκαλίας","https://plato.stanford.edu/entries/aristotle/",39.2,26.3),
        new("buo","Κολωνός (Αθήνα)","Τόπος γέννησης Σοφοκλή κατά την παράδοση","https://academic.oup.com/liverpool-scholarship-online/book/38195/chapter-abstract/333106584",37.99,23.71),
        new("elu","Αλικαρνασσός","Παραδοσιακός τόπος γέννησης Ηροδότου","https://www.iranicaonline.org/articles/herodotus/",37.03,27.43)
    ];
    private void AuthorPlaces15_OnClick(object sender,RoutedEventArgs e)
    {
        var root=new DockPanel{Margin=new Thickness(16)};
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text="Γεωγραφικό ευρετήριο συγγραφέων · αρχικό, τεκμηριωμένο σύνολο. Δεν αποδίδεται τόπος σε μη τεκμηριωμένους συγγραφείς.",TextWrapping=TextWrapping.Wrap});
        var filter=new TextBox{MaxLength=120,Margin=new Thickness(0,8,0,8)};
        System.Windows.Automation.AutomationProperties.SetName(filter,"Φίλτρο τόπου ή συγγραφέα");top.Children.Add(filter);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap};top.Children.Add(status);
        var authors=_viewModel.AllAuthors.ToArray();
        var rows=AuthorPlaces15.Select(p=>(Place:p,Author:authors.FirstOrDefault(a=>a.Id==p.Id))).Where(x=>x.Author!=null)
            .Select(x=>new PlaceRow15(x.Place,x.Author!.Name,x.Author.Id)).ToArray();
        var knownIds=rows.Select(x=>x.AuthorId).ToHashSet(StringComparer.Ordinal);
        var all=rows.Concat(authors.Where(a=>!knownIds.Contains(a.Id)).Select(a=>new PlaceRow15(null,a.Name,a.Id))).ToArray();
        var coverage=new ComboBox{ItemsSource=new[]{"Τεκμηριωμένοι τόποι","Όλοι οι συγγραφείς","Χωρίς τεκμηριωμένο τόπο"},SelectedIndex=0,Margin=new Thickness(0,0,0,6)};
        System.Windows.Automation.AutomationProperties.SetName(coverage,"Κάλυψη γεωγραφικού ευρετηρίου");top.Children.Insert(top.Children.IndexOf(status),coverage);
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        var list=new ListBox{DisplayMemberPath="Caption",HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var source=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)};
        System.Windows.Automation.AutomationProperties.SetName(source,"Βιβλιογραφική πηγή επιλεγμένου τόπου");
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        bottom.Children.Add(source);
        var open=new Button{Content="Έργα συγγραφέα",Margin=new Thickness(0,6,0,0)};bottom.Children.Add(open);
        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        var atlas=new App15Atlas<PlaceRow15>();Grid.SetColumn(atlas,1);body.Children.Add(list);body.Children.Add(atlas);root.Children.Add(body);
        var map=new Button{Content="Άνοιγμα επιλεγμένου τόπου σε OpenStreetMap (διαδίκτυο)",IsEnabled=false};
        App15IconMotion.SetButtonCaption(map,"Άνοιγμα τόπου στο OpenStreetMap (διαδίκτυο)","Document","M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 M2,12 H22 M12,2 V22","AccentBrush");
        bottom.Children.Add(map);
        map.Click+=(_,_)=>{if(list.SelectedItem is PlaceRow15 row&&row.Place!=null)try
        {
            string lat=row.Place.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture),lon=row.Place.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Process.Start(new ProcessStartInfo($"https://www.openstreetmap.org/?mlat={lat}&mlon={lon}#map=10/{lat}/{lon}"){UseShellExecute=true});
        }catch(Exception ex){status.Text=ex.Message;}};
        var dlg=ReferenceWindow("Γεωγραφικός άτλαντας · ενδεικτικές συντεταγμένες",root,1040,680);
        atlas.Selected+=row=>{list.SelectedItem=row;list.ScrollIntoView(row);};
        void Refresh()
        {
            var words=ReferenceTools.Normalize(filter.Text).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            var shown=all.Where(x=>(coverage.SelectedIndex==1||(coverage.SelectedIndex==2?x.Place==null:x.Place!=null))&&words.All(w=>ReferenceTools.Normalize(x.Caption).Contains(w,StringComparison.Ordinal))).ToArray();
            list.ItemsSource=shown;
            atlas.Update(shown.Where(row=>row.Place!=null).Select(row=>new App15Atlas<PlaceRow15>.Point(row,row.Caption,row.Place!.Latitude,row.Place.Longitude)));
            status.Text=$"{shown.Length:N0} εγγραφές · {knownIds.Count:N0}/{authors.Length:N0} συγγραφείς με τεκμηρίωση · {authors.Length-knownIds.Count:N0} χωρίς τόπο";
            source.Clear();
        }
        void Go(){if(list.SelectedItem is PlaceRow15 row){if(_focused)ToggleReaderFocus();_viewModel.BrowseAuthor(row.AuthorId);dlg.Close();}}
        filter.TextChanged+=(_,_)=>Refresh();coverage.SelectionChanged+=(_,_)=>Refresh();open.IsEnabled=false;
        list.SelectionChanged+=(_,_)=>{
            var row=list.SelectedItem as PlaceRow15;atlas.Select(row);map.IsEnabled=row?.Place!=null;open.IsEnabled=row!=null;
            source.Text=row==null?"":row.Place==null?"Δεν έχει καταχωριστεί τεκμηριωμένος τόπος για τον συγγραφέα.":row.Place.Source+" · ενδεικτικές σύγχρονες συντεταγμένες, όχι ακριβής αρχαιολογική θέση.";
        };
        open.Click+=(_,_)=>Go();list.MouseDoubleClick+=(_,_)=>Go();list.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Go();args.Handled=true;}};
        Refresh();dlg.ShowDialog();
    }
    private sealed record PlaceRow15(AuthorPlace15? Place,string Author,string AuthorId)
    {
        public string Caption=>Place==null?$"{Author} · Χωρίς τεκμηριωμένο τόπο":$"{Place.Place} · {Author} · {Place.Association}";
    }

    private void RelatedWork_OnClick(object sender,RoutedEventArgs e)=>_viewModel.OpenRelatedWork();
    private void Collections_OnClick(object sender,RoutedEventArgs e)
    {
        var dialog=ReferenceWindow("Προσωπικές συλλογές",new Grid(),520,460);
        dialog.MinHeight=360;
        var layout=new DockPanel{Margin=new Thickness(16)};
        var controls=new StackPanel();
        DockPanel.SetDock(controls,Dock.Bottom);
        var name=new TextBox{MaxLength=80,Margin=new Thickness(0,8,0,4),ToolTip="Όνομα νέας συλλογής, αντιγράφου ή μετονομασίας"};
        var list=new ListBox{ItemsSource=_viewModel.CollectionNames,MinHeight=100,Background=(Brush)FindResource("PanelBrush")};
        var feedback=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};
        var buttons=new WrapPanel();
        Button ActionButton(string caption,Action action)
        {
            var button=new Button{Content=caption};button.Click+=(_,_)=>action();buttons.Children.Add(button);return button;
        }
        string? Selected()=>list.SelectedItem as string;
        void Reload(string? selected){list.ItemsSource=_viewModel.CollectionNames;list.SelectedItem=selected;}
        ActionButton("Νέα συλλογή",()=>{
            string value=name.Text.Trim();
            if(_viewModel.CreateCollection(value)){Reload(value);name.Clear();feedback.Text="Η συλλογή δημιουργήθηκε.";}
            else feedback.Text="Χρειάζεται μοναδικό όνομα 1–80 χαρακτήρων.";
        });
        void CopyOrRename(bool rename)
        {
            if(Selected() is not { } source){feedback.Text="Επιλέξτε συλλογή.";return;}
            string destination=name.Text.Trim();
            if(!_viewModel.CopyCollection(source,destination,rename)){feedback.Text="Χρειάζεται διαφορετικό, μοναδικό όνομα 1–80 χαρακτήρων.";return;}
            Reload(destination);name.Clear();feedback.Text=rename?"Η συλλογή μετονομάστηκε.":"Δημιουργήθηκε ανεξάρτητο αντίγραφο της συλλογής.";
        }
        ActionButton("Μετονομασία",()=>CopyOrRename(true));
        ActionButton("Αντιγραφή συλλογής",()=>CopyOrRename(false));
        var membership=ActionButton("Προσθήκη / αφαίρεση βιβλίου",()=>{
            if(Selected() is { } n && _viewModel.ToggleCollectionWork(n))
                feedback.Text=_viewModel.InCollection(n)?"Το βιβλίο προστέθηκε.":"Το βιβλίο αφαιρέθηκε.";
        });
        membership.IsEnabled=_viewModel.SelectedWork!=null;
        ActionButton("Προβολή",()=>{
            if(Selected() is not { } n)return;
            if(_focused)ToggleReaderFocus();
            _viewModel.ShowCollection(n);dialog.Close();
        });
        ActionButton("Εξαγωγή προσωπικού αντιγράφου JSON",()=>{
            if(MessageBox.Show(dialog,"Το τοπικό αντίγραφο περιέχει τις προσωπικές σημειώσεις, συλλογές, σελιδοδείκτες, επισημάνσεις και ρυθμίσεις που βρίσκονται τώρα στη μνήμη. Να συνεχίσει η εξαγωγή;","Προσωπικά δεδομένα",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            var target=new SaveFileDialog{Title="Εξαγωγή προσωπικού προφίλ",Filter="JSON (*.json)|*.json",
                FileName="hellenika-reader-backup.json",DefaultExt=".json",AddExtension=true,OverwritePrompt=true};
            if(target.ShowDialog(dialog)!=true)return;
            try{_viewModel.ExportReaderSnapshot(target.FileName);feedback.Text="Το προσωπικό αντίγραφο αποθηκεύτηκε τοπικά.";}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
            {feedback.Text="Η εξαγωγή απέτυχε: "+ex.Message;}
        });
        ActionButton("Ανάκτηση από αντίγραφο JSON",()=>{
            var source=new OpenFileDialog{Filter="JSON (*.json)|*.json",CheckFileExists=true};
            if(source.ShowDialog(dialog)!=true)return;
            if(MessageBox.Show(dialog,"Θα προστεθούν μόνο μη υπάρχουσες καταχωρίσεις. Οι τρέχουσες σημειώσεις και ρυθμίσεις υπερισχύουν σε σύγκρουση. Συνέχεια;","Ανάκτηση",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            try{var r=_viewModel.MergeReaderSnapshot(source.FileName);Reload(null);feedback.Text=$"{r.Added} προσθήκες · {r.Conflicts} συγκρούσεις διατηρήθηκαν · {(r.Saved?"αποθηκεύτηκαν":"μόνο στη μνήμη")}";}
            catch(Exception ex){feedback.Text="Η ανάκτηση απέτυχε: "+ex.Message;}
        });
        ActionButton("Έλεγχος προσωπικών αναφορών",()=>{dialog.Close();ShowAnnotationAudit15();});
        ActionButton("Διαγραφή συλλογής",()=>{
            if(Selected() is not { } n)return;
            if(MessageBox.Show(dialog,"Να διαγραφεί η συλλογή «"+n+"»; Τα έργα και οι σημειώσεις δεν διαγράφονται.","Επιβεβαίωση",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(_viewModel.RemoveCollection(n)){Reload(null);feedback.Text="Η συλλογή αφαιρέθηκε.";}
        });
        list.SelectionChanged+=(_,_)=>{if(Selected() is { } n)feedback.Text=_viewModel.InCollection(n)?"Το επιλεγμένο βιβλίο ανήκει στη συλλογή.":"Το επιλεγμένο βιβλίο δεν ανήκει στη συλλογή.";};
        controls.Children.Add(new TextBlock{Text="Νέο όνομα συλλογής"});controls.Children.Add(name);controls.Children.Add(buttons);controls.Children.Add(feedback);
        layout.Children.Add(controls);layout.Children.Add(list);dialog.Content=layout;dialog.ShowDialog();
    }
    private async void ShowAnnotationAudit15()
    {
        var references=_viewModel.PersonalReferences15();
        var panel=new DockPanel{Margin=new Thickness(12)};
        var summary=new TextBlock{Text="Έλεγχος αναφορών… Καμία αλλαγή στα προσωπικά δεδομένα.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};
        DockPanel.SetDock(summary,Dock.Top);panel.Children.Add(summary);
        var cancel=new Button();App15IconMotion.SetButtonCaption(cancel,"Διακοπή","Stop","M5,5 H19 V19 H5 Z","AccentBrush");
        DockPanel.SetDock(cancel,Dock.Bottom);panel.Children.Add(cancel);
        var list=new ListBox{DisplayMemberPath="Caption",Margin=new Thickness(4)};
        System.Windows.Automation.AutomationProperties.SetName(list,"Έλεγχος προσωπικών αναφορών");panel.Children.Add(list);
        var dialog=ReferenceWindow("Έλεγχος προσωπικών αναφορών",panel,800,480);
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);bool closed=false;
        EventHandler onClosed=(_,_)=>{closed=true;cts.Cancel();};dialog.Closed+=onClosed;
        cancel.Click+=(_,_)=>cts.Cancel();dialog.Show();
        try
        {
            var audit=await Task.Run(()=>{using var repo=new LibraryRepository(OverlayResources.OpenLibrary());return App15ReferenceAudit.Check(references,repo,cts.Token);},cts.Token);
            if(!closed){list.ItemsSource=audit.Rows;summary.Text=$"{audit.Checked} αναφορές · {audit.Issues} εκκρεμότητες (έως 500 εμφανίζονται). Καμία καταχώριση δεν διαγράφηκε ή μετακινήθηκε.";}
        }
        catch(OperationCanceledException){if(!closed)summary.Text="Ο έλεγχος ακυρώθηκε.";}
        catch(Exception ex){if(!closed)summary.Text="Αποτυχία ελέγχου: "+ex.Message;}
        finally{dialog.Closed-=onClosed;cancel.IsEnabled=false;}
    }
    private void CloseReaderTab_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.CloseTabCommand.CanExecute(null))_viewModel.CloseTabCommand.Execute(null);
        if(_viewModel.OpenTabs.Count==0 && _focused)ToggleReaderFocus();
    }
    private void DistractionFree_OnClick(object sender,RoutedEventArgs e)=>ToggleDistractionFree();
    private void ToggleDistractionFree()
    {
        if(!_focused)return;
        _distractionFree=!_distractionFree;
        if(_distractionFree){_oldTocVisibility=TocPanel.Visibility;_oldSideVisibility=SidePanel.Visibility;TocPanel.Visibility=SidePanel.Visibility=Visibility.Collapsed;}
        else{TocPanel.Visibility=_oldTocVisibility;SidePanel.Visibility=_oldSideVisibility;}
        foreach(var element in new FrameworkElement[]{ShellHeader,ShellFooter,ReaderHeading,ReaderToolsScroll15,ReaderActionsScroll15})
            element.Visibility=_distractionFree?Visibility.Collapsed:Visibility.Visible;
        if(_distractionFree)LeftReader.Focus();
    }
    private void ReaderTypography_OnChanged(object sender,SelectionChangedEventArgs e)
    {
        if(LeftReader==null||RightReader==null||ThirdReader==null||FontChoice==null||MarginChoice==null)return;
        string family=(FontChoice.SelectedItem as ComboBoxItem)?.Content?.ToString()??"Georgia";
        double padding=MarginChoice.SelectedIndex switch{0=>8,2=>36,_=>18};
        foreach(var box in new[]{LeftReader,RightReader,ThirdReader}){box.FontFamily=new FontFamily(family);box.Padding=new Thickness(padding,12,padding,12);}
    }
    private void ToggleReaderFocus()
    {
        if(_distractionFree)ToggleDistractionFree();
        var columns=new[]{NavColumn,LeftSplitterColumn,LibraryColumn,RightSplitterColumn,ReaderColumn};
        if(!_focused)
        {
            if(!_viewModel.CanExport)return;
            _previousWidths=columns.Select(c=>c.Width).ToArray();
            for(int i=0;i<4;i++)columns[i].Width=new GridLength(0);
            ReaderColumn.Width=new GridLength(1,GridUnitType.Star);
        }
        else if(_previousWidths!=null)
            for(int i=0;i<columns.Length;i++)columns[i].Width=_previousWidths[i];
        _focused=!_focused;
        if(_focused)_viewModel.OpenCurrentTab();
        ReaderPanel.Visibility=_focused?Visibility.Visible:Visibility.Collapsed;
        LibraryPanel.Visibility=_focused?Visibility.Collapsed:Visibility.Visible;
        NavigationPanel.Visibility=!_focused && NavColumn.Width.Value>0?Visibility.Visible:Visibility.Collapsed;
        NavigationButton.IsEnabled=!_focused;
        FocusButton.Content=_focused?"Βιβλιοθήκη":"Συνέχεια ανάγνωσης";
        UpdateHeader15(ActualWidth);
    }
    private void Library_OnDoubleClick(object sender,MouseButtonEventArgs e)
    {
        if(e.OriginalSource is DependencyObject element &&
            ItemsControl.ContainerFromElement((ItemsControl)sender,element) is ListBoxItem &&
            _viewModel.CanExport && !_focused)ToggleReaderFocus();
    }
    private void ReaderText_OnChanged(object sender,TextChangedEventArgs e)
    {
        _selectedWord="";_selectionReader=null;_selectionQuote="";
        if(sender is TextBox box)box.ScrollToHome();
    }
    // Arrows browse the lists; Enter (or a click on an author) opens.
    private void Library_OnKeyDown(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Enter||_focused||!_viewModel.CanExport)return;
        ToggleReaderFocus();LeftReader.Focus();e.Handled=true;
    }
    private void Authors_OnMouseUp(object sender,MouseButtonEventArgs e)
    {
        if(e.OriginalSource is DependencyObject element &&
            ItemsControl.ContainerFromElement((ItemsControl)sender,element) is ListBoxItem { DataContext:Models.AuthorIndexItem author })
            _viewModel.BrowseAuthor(author.Id);
    }
    private void Authors_OnKeyDown(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Enter||((ListBox)sender).SelectedItem is not Models.AuthorIndexItem author)return;
        _viewModel.BrowseAuthor(author.Id);e.Handled=true;
    }
    private void ResetFont_OnClick(object sender,RoutedEventArgs e)=>_viewModel.ReaderFontSize=20;
    private void Window_OnKeyDown(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.F10 && _focused){ToggleDistractionFree();e.Handled=true;}
        else if(e.Key==Key.Escape && _distractionFree){ToggleDistractionFree();e.Handled=true;}
        else if(e.Key==Key.F11 || (e.Key==Key.Escape && _focused))
        {ToggleReaderFocus();e.Handled=true;}
        else if(Keyboard.Modifiers==ModifierKeys.Alt && (e.Key==Key.Left || e.Key==Key.Right || e.SystemKey==Key.Left || e.SystemKey==Key.Right))
        {var command=(e.Key==Key.Left || e.SystemKey==Key.Left)?_viewModel.PreviousSectionCommand:_viewModel.NextSectionCommand;if(command.CanExecute(null))command.Execute(null);e.Handled=true;}
        else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift) && e.Key==Key.F)
        {if(!_focused)ToggleReaderFocus();if(_distractionFree)ToggleDistractionFree();FindBox.Focus();FindBox.SelectAll();e.Handled=true;}
        else if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key==Key.F)
        { if(_focused)ToggleReaderFocus();SearchBox.Focus();SearchBox.SelectAll();e.Handled=true; }
        else if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key==Key.D)
        {if(_viewModel.ToggleBookmarkCommand.CanExecute(null))_viewModel.ToggleBookmarkCommand.Execute(null);e.Handled=true;}
        else if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key==Key.S)
        {if(_viewModel.SaveNoteCommand.CanExecute(null))_viewModel.SaveNoteCommand.Execute(null);e.Handled=true;}
        else if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key==Key.E)
        {ExportMenu_OnClick(sender,new RoutedEventArgs());e.Handled=true;}
    }
    private void ExportMenu_OnClick(object sender,RoutedEventArgs e)
    {
        if(!_viewModel.CanExport)return;
        var menu=ExportMenuButton.ContextMenu;
        if(menu==null)return;
        menu.PlacementTarget=ExportMenuButton;
        menu.Placement=PlacementMode.Bottom;
        menu.IsOpen=true;
    }
    private void ExportFormat_OnClick(object sender,RoutedEventArgs e)
    {
        string selection=(sender as MenuItem)?.Tag as string ?? "";
        var parts=selection.Split('|',2);
        if(parts.Length!=2)return;
        string format=parts[0], exportMode=parts[1];
        if(format=="pdf") { ExportPdf_OnClick(exportMode);return; }
        if(format=="print") { PrintPdf_OnClick(exportMode);return; }
        var book=_viewModel.EditionDetail;
        var work=_viewModel.EditionWork;
        if(book==null||work==null)return;
        string filter=format switch
        {
            "epub"=>"EPUB (*.epub)|*.epub",
            "docx"=>"Word DOCX (*.docx)|*.docx",
            "html"=>"HTML (*.html)|*.html",
            "txt"=>"Κείμενο UTF-8 (*.txt)|*.txt",
            _=>""
        };
        if(string.IsNullOrEmpty(filter))return;
        var dialog=new SaveFileDialog
        {
            Title="Εξαγωγή έργου · Ἑλληνικὴ Γραμματεία",
            FileName="Hellenika-"+string.Concat(work.Id.Where(c=>char.IsLetterOrDigit(c)||c=='-')),
            Filter=filter,DefaultExt="."+format,AddExtension=true,OverwritePrompt=true
        };
        if(dialog.ShowDialog(this)!=true)return;
        try
        {
            if(work.FrontArtwork==null)work.CoverImage??=_repository.CoverFor(work);
            ReadingExportService.Save(work,book,exportMode,dialog.FileName);
            MessageBox.Show(this,"Το βιβλίο εξήχθη επιτυχώς:\n"+dialog.FileName,"Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Information);
        }
        catch(Exception ex)
        {MessageBox.Show(this,"Αποτυχία εξαγωγής: "+ex.Message,"Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Error);}
    }
    private async void PreviewA5_OnClick(object sender,RoutedEventArgs e)
    {
        if(_viewModel.EditionWork is not { } work || _viewModel.EditionDetail is not { } detail)return;
        try
        {
            if(work.FrontArtwork==null)work.CoverImage??=_repository.CoverFor(work);
            var viewer=new DocumentViewer();
            // Each TOC entry points to its computed physical page in this viewer.
            // The A5 layout supports up to two languages; triple mode remains a screen-only view.
            if(_viewModel.IsTriple) MessageBox.Show(this,"Η τριγλωσσική προβολή αφορά την οθόνη. Η προεπισκόπηση Α5 χρησιμοποιεί αρχαία και νέα ελληνικά.","Προεπισκόπηση Α5");
            var document=await BuildBook(work,detail,_viewModel.IsTriple?"Παράλληλα":_viewModel.ReaderMode,p=>viewer.GoToPage(p));
            if(document==null)return;
            viewer.Document=document;
            System.Windows.Automation.AutomationProperties.SetName(viewer,"Σελίδες έκδοσης Α5");
            var previewPanel=new DockPanel();
            var info=new TextBlock{Text=$"Α5 · 148 × 210 mm · {_viewModel.IsTriple switch { true => "Αρχαία / Νέα ελληνικά", false => _viewModel.ReaderMode }} · Δοκιμαστική προεπισκόπηση",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12)};
            DockPanel.SetDock(info,Dock.Top);previewPanel.Children.Add(info);
            var toolbar=new WrapPanel{Margin=new Thickness(10,0,10,8),VerticalAlignment=VerticalAlignment.Center};
            int total=document.Pages.Count;
            Button NavigationButton(string caption,string motion,string geometry,Action action)
            {
                var button=new Button{Margin=new Thickness(2),Padding=new Thickness(8,5,8,5),MinHeight=32,ToolTip=caption};
                App15IconMotion.SetButtonCaption(button,caption,motion,geometry,"AccentBrush");
                System.Windows.Automation.AutomationProperties.SetName(button,caption);
                button.Click+=(_,_)=>action();toolbar.Children.Add(button);return button;
            }
            NavigationButton("Πρώτη","Previous","M5,4 V20 M19,4 L10,12 L19,20",()=>viewer.GoToPage(1));
            NavigationButton("Προηγούμενη","Previous","M15,4 L7,12 L15,20",()=>viewer.GoToPage(Math.Max(1,viewer.MasterPageNumber-1)));
            NavigationButton("Επόμενη","Next","M9,4 L17,12 L9,20",()=>viewer.GoToPage(Math.Min(total,viewer.MasterPageNumber+1)));
            NavigationButton("Τελευταία","Next","M19,4 V20 M5,4 L14,12 L5,20",()=>viewer.GoToPage(total));
            var position=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
            position.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(DocumentViewer.MasterPageNumber)){Source=viewer,StringFormat="{0} / "+total});
            System.Windows.Automation.AutomationProperties.SetName(position,"Τρέχουσα σελίδα και πλήθος σελίδων");
            toolbar.Children.Add(position);
            var jump=new TextBox{Width=64,MinHeight=32,Margin=new Thickness(2),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Αριθμός φυσικής σελίδας"};
            System.Windows.Automation.AutomationProperties.SetName(jump,"Μετάβαση σε αριθμό σελίδας");toolbar.Children.Add(jump);
            var feedback=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6,0,0,0)};
            System.Windows.Automation.AutomationProperties.SetLiveSetting(feedback,System.Windows.Automation.AutomationLiveSetting.Polite);
            void Jump(){if(int.TryParse(jump.Text,out int p)&&p>=1&&p<=total){viewer.GoToPage(p);feedback.Text="";}else{feedback.Text=$"Επιτρεπτές σελίδες: 1–{total}";jump.Focus();}}
            NavigationButton("Μετάβαση","Next","M4,12 H20 M14,6 L20,12 L14,18",Jump);
            jump.KeyDown+=(_,key)=>{if(key.Key==Key.Enter){Jump();key.Handled=true;}};
            NavigationButton("Σμίκρυνση","Search","M5,12 H19",()=>viewer.Zoom=Math.Clamp(viewer.Zoom-10,25,300));
            NavigationButton("Μεγέθυνση","Search","M5,12 H19 M12,5 V19",()=>viewer.Zoom=Math.Clamp(viewer.Zoom+10,25,300));
            toolbar.Children.Add(feedback);
            DockPanel.SetDock(toolbar,Dock.Top);previewPanel.Children.Add(toolbar);previewPanel.Children.Add(viewer);
            new Window {Title="ΠΡΟΕΠΙΣΚΟΠΗΣΗ Α5 · "+GreekTypography.UpperTitle(work.Title),
               Width=1020,Height=870,MinWidth=690,MinHeight=520,Owner=this,
               WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=previewPanel}.Show();
        }
        catch(Exception ex){MessageBox.Show(this,"Αποτυχία προεπισκόπησης: "+ex.Message,
          "Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Error);}
    }
    /// <summary>Paginates the book in short slices, with progress and a cancel button. Null when cancelled.</summary>
    private async Task<FixedDocument?> BuildBook(Models.WorkRecord work,Models.BookDetail detail,string mode,Action<int>? navigate)
    {
        using var cancel=CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
        var bar=new ProgressBar{Height=8,Maximum=1,Margin=new Thickness(0,10,0,10),Foreground=(Brush)FindResource("AccentBrush")};
        var status=new TextBlock{Text="Σελιδοποίηση…",TextWrapping=TextWrapping.Wrap};
        var stop=new Button{Content="Ακύρωση",IsCancel=true,HorizontalAlignment=HorizontalAlignment.Right};
        var panel=new StackPanel{Margin=new Thickness(18)};
        panel.Children.Add(status);panel.Children.Add(bar);panel.Children.Add(stop);
        var progress=ReferenceWindow("Ετοιμασία σελίδων Α5",panel,430,170);
        progress.MinHeight=150;
        stop.Click+=(_,_)=>cancel.Cancel();
        bool finished=false;
        progress.Closed+=(_,_)=>{if(!finished)cancel.Cancel();};
        // The main window stays responsive for painting, but cannot change the book meanwhile.
        var content=(UIElement)Content;content.IsEnabled=false;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        try
        {
            return await A5BookPrintService.BuildAsync(work,detail,mode,navigate,(done,pages)=>
            {
                // Short books finish before a progress window would be worth showing.
                if(!progress.IsVisible&&timer.ElapsedMilliseconds>600)progress.Show();
                bar.Value=done;status.Text=$"Σελιδοποίηση… {pages:N0} σελίδες ({done:P0})";
            },cancel.Token);
        }
        catch(OperationCanceledException){return null;}
        finally{finished=true;if(!_closed.IsCancellationRequested){progress.Close();content.IsEnabled=true;}}
    }
    private async void ExportPdf_OnClick(string exportMode)
    {
        if(_viewModel.EditionWork is not { } work||_viewModel.EditionDetail is not { } book)return;
        var dialog=new SaveFileDialog { Title="Εξαγωγή βιβλίου PDF Α5",Filter="PDF (*.pdf)|*.pdf",
            FileName="Hellenika-"+string.Concat(work.Id.Where(c=>char.IsLetterOrDigit(c)||c=='-')),
            DefaultExt=".pdf",AddExtension=true,OverwritePrompt=true };
        if(dialog.ShowDialog(this)!=true)return;
        try
        {
            if(work.FrontArtwork==null)work.CoverImage??=_repository.CoverFor(work);
            var document=await BuildBook(work,book,exportMode,null);
            if(document==null)return;
            using var cancel=CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
            var bar=new ProgressBar{Minimum=0,Maximum=document.Pages.Count,Height=8,Margin=new Thickness(0,8,0,8)};
            var label=new TextBlock{Text="Δημιουργία PDF Α5…"};
            var stop=new Button{Content="Ακύρωση",HorizontalAlignment=HorizontalAlignment.Right};
            var panel=new StackPanel{Margin=new Thickness(18)};panel.Children.Add(label);panel.Children.Add(bar);panel.Children.Add(stop);
            var progress=ReferenceWindow("Εξαγωγή PDF",panel,430,170);
            bool finished=false;stop.Click+=(_,_)=>cancel.Cancel();progress.Closed+=(_,_)=>{if(!finished)cancel.Cancel();};
            var content=(UIElement)Content;content.IsEnabled=false;
            try
            {
                progress.Show();
                await DirectPdfExport.SaveAsync(document,work.Title,dialog.FileName,(n,total)=>
                {bar.Value=n;label.Text=$"Δημιουργία PDF Α5… {n:N0}/{total:N0} σελίδες";},cancel.Token);
            }
            catch(OperationCanceledException){return;}
            finally {finished=true;if(!_closed.IsCancellationRequested){progress.Close();content.IsEnabled=true;}}
            MessageBox.Show(this,"Το PDF Α5 δημιουργήθηκε με ενεργά περιεχόμενα:\n"+dialog.FileName,
                "Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Information);
        }
        catch(Exception ex)
        {MessageBox.Show(this,"Αποτυχία εξαγωγής PDF: "+ex.Message,"Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Error);}
    }
    private async void PrintPdf_OnClick(string exportMode)
    {
        var book=_viewModel.EditionDetail;var work=_viewModel.EditionWork;
        if(book==null||work==null)return;
        try
        {
            if(work.FrontArtwork==null)work.CoverImage??=_repository.CoverFor(work);
            // Paginate BEFORE showing the printer dialog. Never fit A5 contents
            // to an unknown printer page size (the former source of clipped margins).
            var document=await BuildBook(work,book,exportMode,null);
            if(document==null)return;
            var dialog=new PrintDialog();
            var ticket=dialog.PrintTicket??new PrintTicket();
            ticket.PageMediaSize=new PageMediaSize(PageMediaSizeName.ISOA5);
            ticket.PageOrientation=PageOrientation.Portrait;
            dialog.PrintTicket=ticket;
            if(dialog.ShowDialog()!=true)return;
            var media=dialog.PrintTicket?.PageMediaSize;
            if(media?.Width is double w && media.Height is double h &&
               (Math.Abs(w-A5BookPrintService.Width)>10 || Math.Abs(h-A5BookPrintService.Height)>10))
            {
                MessageBox.Show(this,"Επέλεξε χαρτί ISO A5 (148 × 210 mm) στις ιδιότητες του εκτυπωτή/PDF. Η εξαγωγή ακυρώθηκε για να μη χαλάσουν τα περιθώρια.",
                    "Έλεγχος μεγέθους χαρτιού",MessageBoxButton.OK,MessageBoxImage.Warning);
                return;
            }
            dialog.PrintDocument(document.DocumentPaginator,"Ἑλληνικὴ Γραμματεία · A5 · "+work.Title);
        }
        catch(Exception ex)
        {MessageBox.Show(this,"Αποτυχία εκτύπωσης/PDF: "+ex.Message,"Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Error);}
    }
    private void ManuscriptsA_OnClick(object sender,RoutedEventArgs e)=>ManuscriptNavigator15();
    private static bool SameContent(string path,Stream embedded)
    {
        using var current=File.OpenRead(path);
        if(current.Length!=embedded.Length)return false;
        embedded.Position=0;
        var first=System.Security.Cryptography.SHA256.HashData(current);
        var second=System.Security.Cryptography.SHA256.HashData(embedded);
        return first.SequenceEqual(second);
    }
    private static string ExtractManuscript15(CancellationToken token)
    {
        const string file="Manuscripts-Volume-A.pdf";
        using var embedded=OverlayResources.OpenManuscript(true)??throw new FileNotFoundException("Δεν βρέθηκε ο ενσωματωμένος τόμος "+file);
        if(DataIntegrity.Enforced&&!OverlayResources.IsOverlayAvailable&&!DataIntegrity.Matches(embedded,DataIntegrity.ManuscriptASha256))
            throw new InvalidDataException("Ο τόμος διαφέρει από την ελεγμένη έκδοση.");
        string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Hellenika-1.5-preview","Manuscripts");
        Directory.CreateDirectory(directory);
        string path=Path.Combine(directory,file);
        token.ThrowIfCancellationRequested();
        if(!File.Exists(path)||!SameContent(path,embedded))
        {
            embedded.Position=0;
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var output=File.Create(temporary))
                {
                    byte[] buffer=new byte[65536];int n;
                    while((n=embedded.Read(buffer,0,buffer.Length))!=0){token.ThrowIfCancellationRequested();output.Write(buffer,0,n);}
                }
                token.ThrowIfCancellationRequested();File.Move(temporary,path,true);
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        return path;
    }
    private void ManuscriptNavigator15()
    {
        var root=new DockPanel{Margin=new Thickness(16)};
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text="Πλοήγηση στον πραγματικό ενσωματωμένο τόμο PDF. Η αναζήτηση χρησιμοποιεί μόνο το υπάρχον στρώμα κειμένου, χωρίς εικασία ή OCR.",TextWrapping=TextWrapping.Wrap});
        var tools=new WrapPanel{Margin=new Thickness(0,8,0,4)};top.Children.Add(tools);
        var page=new TextBox{Width=84,MaxLength=7,Text="1",VerticalContentAlignment=VerticalAlignment.Center};
        System.Windows.Automation.AutomationProperties.SetName(page,"Αριθμός φυσικής σελίδας PDF");
        var prev=new Button{Content="←"};var next=new Button{Content="→"};var go=new Button{Content="Προβολή κειμένου σελίδας"};var open=new Button{Content="Άνοιγμα σελίδας PDF"};var copy=new Button{Content="Αντιγραφή παραπομπής"};var cancel=new Button{Content="Ακύρωση"};
        System.Windows.Automation.AutomationProperties.SetName(prev,"Προηγούμενη σελίδα");System.Windows.Automation.AutomationProperties.SetName(next,"Επόμενη σελίδα");
        foreach(var element in new FrameworkElement[]{prev,page,next,go,open,copy,cancel})tools.Children.Add(element);
        App15IconMotion.SetButtonCaption(prev,"Πίσω","Previous","M15,4 L7,12 L15,20","AccentBrush");
        App15IconMotion.SetButtonCaption(next,"Επόμενη","Next","M9,4 L17,12 L9,20","AccentBrush");
        App15IconMotion.SetButtonCaption(go,"Κείμενο σελίδας","Document","M5,3 H15 L19,7 V21 H5 Z M15,3 V8 H19","AccentBrush");
        App15IconMotion.SetButtonCaption(open,"Άνοιγμα PDF","Book","M12,6 Q8,3 3,5 V19 Q8,17 12,20 Q16,17 21,19 V5 Q16,3 12,6 V20","AccentBrush");
        App15IconMotion.SetButtonCaption(copy,"Παραπομπή","Document","M8,3 H20 V16 H8 Z M4,7 V21 H16","AccentBrush");
        App15IconMotion.SetButtonCaption(cancel,"Ακύρωση","Close","M5,5 L19,19 M19,5 L5,19","AccentBrush");
        var find=new DockPanel{Margin=new Thickness(0,4,0,4)};top.Children.Add(find);
        var search=new Button{Content="Αναζήτηση στον τόμο"};DockPanel.SetDock(search,Dock.Right);find.Children.Add(search);
        var query=new TextBox{MaxLength=160};System.Windows.Automation.AutomationProperties.SetName(query,"Αναζήτηση στο κείμενο χειρογράφων");find.Children.Add(query);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};top.Children.Add(status);
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        var list=new ListBox{DisplayMemberPath="Caption",Margin=new Thickness(0,0,6,0)};
        var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(detail,1);
        System.Windows.Automation.AutomationProperties.SetName(list,"Σελίδες αποτελεσμάτων");System.Windows.Automation.AutomationProperties.SetName(detail,"Κείμενο επιλεγμένης σελίδας PDF");
        grid.Children.Add(list);grid.Children.Add(detail);root.Children.Add(grid);
        var dlg=ReferenceWindow("Χειρόγραφα · ευρετήριο και πλοήγηση",root,1040,680);
        App15ManuscriptIndex.Document? document=null;CancellationTokenSource? active=null;bool closed=false;
        int CurrentPage()=>document==null?0:int.TryParse(page.Text,out int value)&&value>=1&&value<=document.PageCount?value:0;
        void Idle()
        {
            foreach(var b in new[]{prev,next,go,open,copy,search})b.IsEnabled=document!=null&&active==null;
            cancel.IsEnabled=active!=null;
        }
        async Task Run(Func<CancellationToken,Task> action)
        {
            if(active!=null)return;
            using var cts=new CancellationTokenSource();active=cts;Idle();
            try{await action(cts.Token);}
            catch(OperationCanceledException){if(!closed)status.Text="Η εργασία ακυρώθηκε.";}
            catch(Exception ex){if(!closed)status.Text="Αποτυχία: "+ex.Message;}
            finally{active=null;if(!closed)Idle();}
        }
        async Task Read()
        {
            int p=CurrentPage();if(document==null||p==0){status.Text="Εισαγάγετε έγκυρο αριθμό σελίδας.";return;}
            var doc=document;
            await Run(async token=>{
                var result=await Task.Run(()=>App15ManuscriptIndex.ReadPage(doc,p),token);
                if(closed||token.IsCancellationRequested)return;
                detail.Text=string.IsNullOrWhiteSpace(result.Text)?"Δεν υπάρχει αναγνώσιμο στρώμα κειμένου. Ανοίξτε την εικόνα της σελίδας στο PDF.":result.Text;
                status.Text=$"Σελίδα {p:N0}/{doc.PageCount:N0} · SHA-256 {doc.Sha256}";
            });
        }
        async Task Search()
        {
            if(document==null||string.IsNullOrWhiteSpace(query.Text))return;
            var doc=document;string term=query.Text;
            await Run(async token=>{
                list.ItemsSource=null;detail.Clear();
                var progress=new Progress<int>(p=>{if(!closed)status.Text=$"Έλεγχος σελίδων {p:N0}/{doc.PageCount:N0}…";});
                var result=await Task.Run(()=>App15ManuscriptIndex.Search(doc,term,progress,token),token);
                if(closed||token.IsCancellationRequested)return;
                list.ItemsSource=result.Entries;
                status.Text=$"{result.Total:N0} σελίδες με ευρήματα · {result.Entries.Length:N0} εμφανίζονται · {result.Textless:N0} χωρίς κείμενο · {result.Failed:N0} μη αναγνώσιμες.";
            });
        }
        prev.Click+=async (_,_)=>{if(document!=null){page.Text=Math.Max(1,CurrentPage()-1).ToString();await Read();}};
        next.Click+=async (_,_)=>{if(document!=null){page.Text=Math.Min(document.PageCount,CurrentPage()+1).ToString();await Read();}};
        go.Click+=async (_,_)=>await Read();page.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter){args.Handled=true;await Read();}};
        search.Click+=async (_,_)=>await Search();query.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter){args.Handled=true;await Search();}};
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is App15ManuscriptIndex.PageEntry entry){page.Text=entry.Page.ToString();detail.Text=entry.Text;}};
        list.MouseDoubleClick+=async (_,_)=>await Read();list.KeyDown+=async (_,args)=>{if(args.Key==Key.Enter){args.Handled=true;await Read();}};
        open.Click+=(_,_)=>{int p=CurrentPage();if(document==null||p==0)return;try
        {
            bool fragment=App15ManuscriptIndex.OpenPage(document,p);
            status.Text=fragment?$"Ζητήθηκε σελίδα {p} στον τοπικό προβολέα Edge.":$"Ο τόμος ανοίχθηκε. Μεταβείτε χειροκίνητα στη σελίδα {p}.";
        }catch(Exception ex){status.Text=ex.Message;}};
        copy.Click+=(_,_)=>{int p=CurrentPage();if(document==null||p==0)return;try{Clipboard.SetText($"Χειρόγραφα — τόμος Α, φυσική σελίδα PDF {p}, SHA-256 {document.Sha256}");status.Text="Η παραπομπή αντιγράφηκε.";}catch(Exception ex){status.Text=ex.Message;}};
        cancel.Click+=(_,_)=>active?.Cancel();dlg.Closed+=(_,_)=>{closed=true;active?.Cancel();};
        dlg.Loaded+=async (_,_)=>await Run(async token=>{
            status.Text="Ανάγνωση πραγματικού τόμου…";
            var doc=await Task.Run(()=>App15ManuscriptIndex.Inspect(ExtractManuscript15(token),token),token);
            if(closed||token.IsCancellationRequested)return;
            document=doc;status.Text=$"{doc.PageCount:N0} φυσικές σελίδες · SHA-256 {doc.Sha256}";
        });
        Idle();dlg.ShowDialog();
    }
}
