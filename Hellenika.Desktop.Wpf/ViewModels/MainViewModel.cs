using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly LibraryRepository _repository;
    // The offline catalogue is immutable during a reader session. Sort once, not for every search/filter.
    private readonly IReadOnlyList<WorkRecord> _sortedWorks;
    private readonly ReaderStateStore _state;
    private (string Work,string Section)? _noteTarget; // the section the note box belongs to
    private bool _noteDirty;
    internal PersonalReference15[] PersonalReferences15(){CommitNote();return _state.PersonalReferences15();}
    internal sealed record PersonalLibraryRow(string WorkId,string SectionRef,string Kind,string Author,string Title,string Text,bool CatalogueMatch)
    {
        public string Caption=>$"{Kind} · {Author} — {Title} · {SectionRef}"+(CatalogueMatch?"":" · Χωρίς μοναδική αντιστοίχιση");
        public string SearchKey=>GreekAlphabet.Key(Caption+" "+Text);
    }
    internal IReadOnlyList<PersonalLibraryRow> PersonalLibraryRows()
    {
        CommitNote();
        var catalogue=_repository.Works.GroupBy(w=>w.Id,StringComparer.Ordinal)
            .Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.Ordinal);
        return _state.PersonalReferences15().Select(reference=>{
            var work=catalogue.GetValueOrDefault(reference.Work);
            string text=reference.Kind=="Σημείωση"?_state.GetNote(reference.Work,reference.Section):
                reference.Highlight?.Quote??"";
            return new PersonalLibraryRow(reference.Work,reference.Section,reference.Kind,
                work?.AuthorName??"Άγνωστος συγγραφέας",work?.Title??reference.Work,text,work!=null);
        }).OrderBy(row=>GreekAlphabet.SortKey(row.Author),StringComparer.Ordinal)
          .ThenBy(row=>GreekAlphabet.SortKey(row.Title),StringComparer.Ordinal)
          .ThenBy(row=>row.SectionRef,StringComparer.Ordinal).ThenBy(row=>row.Kind,StringComparer.Ordinal).ToArray();
    }
    internal bool OpenPersonalLibraryRow(PersonalLibraryRow row)
    {
        var work=UniqueWorkFor(row.WorkId);
        if(work==null||string.IsNullOrWhiteSpace(row.SectionRef))return false;
        var book=ReferenceEquals(SelectedWork,work)?_detail:_repository.ReadBook(work);
        if(book==null||book.Sections.Count(s=>s.Ref==row.SectionRef)!=1)return false;
        SelectedWork=work;
        if(!TryNavigateReference(row.WorkId,row.SectionRef))return false;
        OpenCurrentTab();
        return true;
    }
    public string StateWarning=>_state.SaveError.Length>0?_state.SaveError:_state.LoadWarning;
    public string LoadWarning=>_state.LoadWarning;
    private IReadOnlyList<WorkRecord> _filtered=[];
    private BookDetail? _detail;
    private WorkRecord? _selectedWork;
    private string _query="";
    private string? _authorFilter;
    private string _genre="Όλα τα είδη";
    private string _coverage="Όλες οι μεταφράσεις";
    private bool _listMode;
    private string _mode="Παράλληλα";
    private string _findText="";
    private string _findStatus="";
    private string _noteText="";
    private string _readError="";
    private bool _bookmarksOnly;
    private bool _favoritesOnly;
    private string? _collectionFilter;
    public IReadOnlyList<string> CollectionNames=>_state.CollectionNames;
    public bool CreateCollection(string name)
    {
        if(!_state.CreateCollection(name))return false;
        Changed(nameof(CollectionNames));return true;
    }
    public bool CopyCollection(string source,string destination,bool rename)
    {
        destination=destination.Trim();
        if(!_state.CopyCollection(source,destination,rename))return false;
        if(rename&&string.Equals(_collectionFilter,source,StringComparison.OrdinalIgnoreCase))
        {
            _collectionFilter=destination;RefreshFilter();Changed(nameof(LibraryHeader));
        }
        Changed(nameof(CollectionNames));return true;
    }
    public bool RemoveCollection(string name)
    {
        if(!_state.DeleteCollection(name))return false;
        if(string.Equals(_collectionFilter,name,StringComparison.OrdinalIgnoreCase))SelectAuthor(null);
        Changed(nameof(CollectionNames));return true;
    }
    public bool InCollection(string name)=>_selectedWorkUnique&&SelectedWork!=null&&_state.CollectionContains(name,SelectedWork.Id);
    public bool ToggleCollectionWork(string name)
    {
        if(!_selectedWorkUnique||SelectedWork==null||!_state.ToggleCollectionWork(name,SelectedWork.Id))return false;
        if(_collectionFilter!=null)RefreshFilter();
        return true;
    }
    public void ShowCollection(string name)
    {
        _bookmarksOnly=false;_favoritesOnly=false;_collectionFilter=name;_authorFilter=null;_letterFilter=null;
        _genre="Όλα τα είδη";_coverage="Όλες οι μεταφράσεις";_query="";
        Changed(nameof(SelectedGenre));Changed(nameof(SelectedCoverage));Changed(nameof(SearchText));
        ChangeView(false);RefreshFilter();
    }
    private bool _openingTab;
    public ObservableCollection<WorkRecord> OpenTabs {get;}=[];
    public WorkRecord? ActiveTab {get=>_selectedWork;set{if(value!=null)SelectedWork=value;}}
    public string FavoriteLabel=>_selectedWorkUnique&&SelectedWork!=null&&_state.IsFavorite(SelectedWork.Id)?"Στα αγαπημένα":"Αγαπημένο";
    public ICommand FavoritesCommand {get;}
    public ICommand ToggleFavoriteCommand {get;}
    public ICommand CloseTabCommand {get;}
    public void OpenCurrentTab()
    {
        if(SelectedWork==null||!CanExport)return;
        if(_selectedWorkUnique)_state.RecordOpened(SelectedWork.Id);
        if(!OpenTabs.Contains(SelectedWork))OpenTabs.Add(SelectedWork);
        SavePosition();
        Changed(nameof(ActiveTab));
    }
    private void CloseTab()
    {
        if(SelectedWork==null||_openingTab)return;
        var old=SelectedWork;int index=OpenTabs.IndexOf(old);if(index<0)return;
        _openingTab=true;
        try{OpenTabs.Remove(old);if(OpenTabs.Count>0)SelectedWork=OpenTabs[Math.Clamp(index-1,0,OpenTabs.Count-1)];}
        finally{_openingTab=false;Changed(nameof(ActiveTab));}
    }
    private int _page;
    private string? _letterFilter;
    private bool _isAuthorView;
    private int _sectionIndex;
    private bool _preserveUnresolvedPosition;
    private bool _selectedWorkUnique;
    private HashSet<string> _uniqueSectionRefs=new(StringComparer.Ordinal);
    private double _readerFontSize=20;
    private const int PageSize=30;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
    public ObservableCollection<WorkRecord> PageItems { get; }=[];
    public ObservableCollection<AuthorIndexItem> AuthorItems {get;}=[];
    public IReadOnlyList<AuthorIndexItem> AllAuthors {get;}
    public IReadOnlyList<AlphabetEntry> AlphabetLetters {get;}=
       [new AlphabetEntry{Label="Όλα",Letter=null}, ..GreekAlphabet.Letters.Select(c=>new AlphabetEntry{Label=c.ToString(),Letter=c.ToString()})];
    public IReadOnlyList<string> SeriesOptions {get;}=[CatalogueSeries.Ancient,CatalogueSeries.Medieval,CatalogueSeries.Pending];
    private string _selectedSeries=CatalogueSeries.Ancient;
    public string SelectedSeries
    {
        get=>_selectedSeries;
        set
        {
            if(value==_selectedSeries||!SeriesOptions.Contains(value))return;
            CommitNote();
            ChangeSeries(value);
            SelectedWork=PageItems.FirstOrDefault();
        }
    }
    private void ChangeSeries(string series)
    {
        if(_selectedSeries==series)return;
        _selectedSeries=series;
        _collectionFilter=null;_bookmarksOnly=false;_favoritesOnly=false;_authorFilter=null;_letterFilter=null;
        _query="";_genre="Όλα τα είδη";_coverage="Όλες οι μεταφράσεις";
        Changed(nameof(SelectedSeries));Changed(nameof(SearchText));Changed(nameof(SelectedGenre));Changed(nameof(SelectedCoverage));
        Changed(nameof(TotalWorkCount));Changed(nameof(CatalogCaption));Changed(nameof(InstalledLibraryCaption));Changed(nameof(CurrentSeriesAuthors));
        ChangeView(false);RefreshFilter();
    }
    public IReadOnlyList<string> GenreOptions {get;}
    public IReadOnlyList<string> CoverageOptions {get;}=["Όλες οι μεταφράσεις","Νέα ελληνικά πλήρη","English πλήρη","Και οι δύο πλήρεις","Χωρίς πλήρεις μεταφράσεις"];
    public string SelectedGenre {get=>_genre;set{if(string.IsNullOrWhiteSpace(value)||_genre==value)return;_genre=value;Changed();RefreshFilter();}}
    public string SelectedCoverage {get=>_coverage;set{if(string.IsNullOrWhiteSpace(value)||_coverage==value)return;_coverage=value;Changed();RefreshFilter();}}
    public bool IsListMode {get=>_listMode;set{if(_listMode==value)return;_listMode=value;Changed();Changed(nameof(TilesVisibility));Changed(nameof(ListVisibility));}}
    public Visibility TilesVisibility=>!_isAuthorView&&!_listMode?Visibility.Visible:Visibility.Collapsed;
    public Visibility ListVisibility=>!_isAuthorView&&_listMode?Visibility.Visible:Visibility.Collapsed;
    public ICommand ShowAuthorsCommand {get;}
    public ICommand FilterLetterCommand {get;}
    public ICommand AllWorksCommand { get; }
    public ICommand AristotleCommand { get; }
    public ICommand BookmarkedWorksCommand { get; }
    public ICommand PreviousPageCommand { get; }
    public ICommand NextPageCommand { get; }
    public ICommand PreviousSectionCommand { get; }
    public ICommand NextSectionCommand { get; }
    public ICommand SetAncientCommand { get; }
    public ICommand SetModernCommand { get; }
    public ICommand SetEnglishCommand { get; }
    public ICommand SetParallelCommand { get; }
    public ICommand SetParallelEnglishCommand { get; }
    public ICommand SetTripleCommand { get; }
    public ICommand IncreaseFontCommand { get; }
    public ICommand DecreaseFontCommand { get; }
    public ICommand ToggleBookmarkCommand { get; }
    public ICommand SaveNoteCommand { get; }
    public ICommand FindNextCommand { get; }

    public MainViewModel(LibraryRepository repository,ReaderStateStore? state=null)
    {
        _repository=repository;
        _state=state??ReaderStateStore.Open();
        _state.StatusChanged+=()=>Changed(nameof(StateWarning));
        LibraryProgress=InstalledWorkProgress(repository.Works,repository.HasInstalledEdition,repository.SynopsisCount);
        _sortedWorks=repository.Works.OrderBy(w=>GreekAlphabet.SortKey(w.Title),StringComparer.Ordinal)
            .ThenBy(w=>GreekAlphabet.SortKey(w.AuthorName),StringComparer.Ordinal).ToArray();
        if(!_sortedWorks.Any(w=>w.EditorialSeries==_selectedSeries))
            _selectedSeries=_sortedWorks.Any(w=>w.EditorialSeries==CatalogueSeries.Pending)?CatalogueSeries.Pending:CatalogueSeries.Medieval;
        GenreOptions=["Όλα τα είδη",..repository.Works.Select(w=>w.Genre).Where(g=>!string.IsNullOrWhiteSpace(g)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(g=>g,StringComparer.CurrentCultureIgnoreCase)];
        AllAuthors=repository.Works.GroupBy(w=>w.AuthorId).Select(g=>new AuthorIndexItem {
            Id=g.Key, Name=g.First().AuthorName, WorkCount=g.Count()
        }).OrderBy(a=>GreekAlphabet.SortKey(a.Name),StringComparer.Ordinal).ToList();
        ShowAuthorsCommand=new RelayCommand(_=>ShowAuthors());
        FilterLetterCommand=new RelayCommand(o=>SelectLetter((o as AlphabetEntry)?.Letter));
        _mode=new[]{"Αρχαίο","Νέα ελληνικά","English","Παράλληλα","Παράλληλα · English","Τρεις γλώσσες"}.Contains(_state.Mode)?_state.Mode:"Παράλληλα";
        _readerFontSize=Math.Clamp(_state.FontSize,14,34);
        AllWorksCommand=new RelayCommand(_=>SelectAuthor(null));
        AristotleCommand=new RelayCommand(_=>SelectAuthor("hgw"));
        BookmarkedWorksCommand=new RelayCommand(_=>ShowBookmarkedWorks());
        FavoritesCommand=new RelayCommand(_=>{_collectionFilter=null;_bookmarksOnly=false;_favoritesOnly=true;_authorFilter=null;_letterFilter=null;ChangeView(false);RefreshFilter();});
        ToggleFavoriteCommand=new RelayCommand(_=>{if(_selectedWorkUnique&&SelectedWork is { } w){_state.ToggleFavorite(w.Id);Changed(nameof(FavoriteLabel));if(_favoritesOnly)RefreshFilter();}},_=>_selectedWorkUnique&&SelectedWork!=null);
        CloseTabCommand=new RelayCommand(_=>CloseTab(),_=>SelectedWork!=null&&OpenTabs.Contains(SelectedWork));
        PreviousPageCommand=new RelayCommand(_=>ChangePage(-1),_=>_page>0);
        NextPageCommand=new RelayCommand(_=>ChangePage(1),_=>_page+1<PageCount);
        PreviousSectionCommand=new RelayCommand(_=>ChangeSection(-1),_=>_sectionIndex>0);
        NextSectionCommand=new RelayCommand(_=>ChangeSection(1),_=>_detail!=null && _sectionIndex<_detail.Sections.Count-1);
        SetAncientCommand=new RelayCommand(_=>SetMode("Αρχαίο"));
        SetModernCommand=new RelayCommand(_=>SetMode("Νέα ελληνικά"));
        SetEnglishCommand=new RelayCommand(_=>SetMode("English"));
        SetParallelCommand=new RelayCommand(_=>SetMode("Παράλληλα"));
        SetParallelEnglishCommand=new RelayCommand(_=>SetMode("Παράλληλα · English"));
        SetTripleCommand=new RelayCommand(_=>SetMode("Τρεις γλώσσες"));
        IncreaseFontCommand=new RelayCommand(_=>ReaderFontSize=Math.Min(34,ReaderFontSize+2));
        DecreaseFontCommand=new RelayCommand(_=>ReaderFontSize=Math.Max(14,ReaderFontSize-2));
        ToggleBookmarkCommand=new RelayCommand(_=>ToggleBookmark(),_=>CanAnnotate);
        SaveNoteCommand=new RelayCommand(_=>SaveNote(),_=>CanAnnotate);
        FindNextCommand=new RelayCommand(_=>FindNext(),_=>Current!=null&&!string.IsNullOrWhiteSpace(_findText));
        RefreshFilter();
        var last=_state.RecentWorkIds.Append(_state.LastWork).Select(UniqueWorkFor).OfType<WorkRecord>().FirstOrDefault();
        if(last!=null)
        {
            if(last.EditorialSeries!=SelectedSeries)ChangeSeries(last.EditorialSeries);
            if(!PageItems.Contains(last)) { _authorFilter=null;RefreshFilter(); }
            int index=_filtered.ToList().FindIndex(w=>w.Id==last.Id);
            if(index>=0) { _page=index/PageSize; ShowPage(); }
            SelectedWork=last;
        }
        else SelectedWork=PageItems.FirstOrDefault();
    }
    public bool IsAuthorView => _isAuthorView;
    public Visibility AuthorsVisibility=>_isAuthorView?Visibility.Visible:Visibility.Collapsed;
    public Visibility WorksVisibility=>_isAuthorView?Visibility.Collapsed:Visibility.Visible;
    public string AuthorCaption=>$"{AuthorItems.Count} συγγραφείς · Α–Ω";
    public string SearchText {get=>_query;set{if(_query==value)return;_query=value;Changed();RefreshFilter();}}
    public string LibraryHeader=>_isAuthorView?"Συγγραφείς · "+SelectedSeries:_collectionFilter!=null?"Συλλογή · "+_collectionFilter:_favoritesOnly?"Αγαπημένα έργα":_bookmarksOnly?"Σελιδοδείκτες · Επιλεγμένα έργα":_authorFilter is { } id?$"{AllAuthors.FirstOrDefault(a=>a.Id==id)?.Name??id} · έργα":SelectedSeries+" · Όλα τα έργα";
    public int TotalWorkCount=>_repository.Works.Count(w=>w.EditorialSeries==SelectedSeries);
    private WorkRecord? UniqueWorkFor(string? id)
    {
        if(string.IsNullOrWhiteSpace(id))return null;
        var matches=_repository.Works.Where(w=>w.Id==id).Take(2).ToArray();
        return matches.Length==1?matches[0]:null;
    }
    public IReadOnlyList<WorkRecord> RecentWorks15=>_state.RecentWorkIds.Select(UniqueWorkFor).OfType<WorkRecord>().ToArray();
    public (int Added,int Conflicts,bool Saved) MergeReaderSnapshot(string path)
    {
        CommitNote();
        var result=_state.MergeSnapshot(path);
        RefreshSection();Changed(nameof(CollectionNames));Changed(nameof(FavoriteLabel));RefreshFilter();
        return result;
    }
    public IReadOnlyList<AuthorIndexItem> CurrentSeriesAuthors=>_sortedWorks
        .Where(w=>w.EditorialSeries==SelectedSeries).GroupBy(w=>w.AuthorId)
        .Select(g=>new AuthorIndexItem{Id=g.Key,Name=g.First().AuthorName,WorkCount=g.Count()})
        .OrderBy(a=>GreekAlphabet.SortKey(a.Name),StringComparer.Ordinal).ToArray();
    public string CatalogCaption=>$"{TotalWorkCount:N0} έργα · {CurrentSeriesAuthors.Count:N0} συγγραφείς";
    public string SelectedWorkMeta=>SelectedWork is { } w?$"{w.Genre} · {w.CoverageText}":"";
    public string SelectedAuthorMeta=>SelectedWork is { } w?$"{AllAuthors.FirstOrDefault(a=>a.Id==w.AuthorId)?.WorkCount??0} έργα στον κατάλογο":"";
    public string SelectionActionLabel=>SelectedWork is { } w&&!string.IsNullOrEmpty(_state.PositionFor(w.Id))?"Συνέχεια ανάγνωσης":"Άνοιγμα βιβλίου";
    public IReadOnlyList<ProgressMetric> LibraryProgress { get; }
    public string InstalledLibraryCaption=>$"Τοπική βιβλιοθήκη · {TotalWorkCount:N0} καταχωρίσεις";
    // Catalog and admitted translation overlays belong to this installed build.
    // Unknown, ambiguous or inconsistent counts do not qualify as complete.
    internal static IReadOnlyList<ProgressMetric> InstalledWorkProgress(IEnumerable<WorkRecord> source,Func<WorkRecord,bool> installed,int? synopsisCount=null)
    {
        var all=source.ToArray();
        var unique=all.Where(w=>!string.IsNullOrWhiteSpace(w.Id)).GroupBy(w=>w.Id,StringComparer.Ordinal)
            .Where(g=>g.Count()==1).Select(g=>g.Single()).Where(installed).ToArray();
        bool Greek(WorkRecord w)=>w.GreekTotal>0&&w.GreekTranslated==w.GreekTotal;
        bool English(WorkRecord w)=>w.EnglishTotal>0&&w.EnglishTranslated==w.EnglishTotal;
        var metrics=new List<ProgressMetric>
        {
            new("Ενσωματωμένα έργα",unique.Length,all.Length),
            new("Έργα με πλήρη ΝΕ",unique.Count(Greek),unique.Length),
            new("Έργα με πλήρη EN",unique.Count(English),unique.Length),
            new("Πλήρη ΝΕ + EN",unique.Count(w=>Greek(w)&&English(w)),unique.Length)
        };
        if(synopsisCount is int n)metrics.Add(new("Συνόψεις καταλόγου",n,all.Length));
        return metrics;
    }
    public IReadOnlyList<ProgressMetric> SelectedInstalledProgress
    {
        get
        {
            var all=_detail?.Sections??Array.Empty<ReadingSection>();
            var unique=all.Where(s=>!string.IsNullOrWhiteSpace(s.Ref)).GroupBy(s=>s.Ref,StringComparer.Ordinal)
                .Where(g=>g.Count()==1).Select(g=>g.Single()).ToArray();
            bool Original(ReadingSection s)=>!string.IsNullOrWhiteSpace(s.Ancient);
            bool Greek(ReadingSection s)=>Original(s)&&!string.IsNullOrWhiteSpace(s.Modern);
            bool English(ReadingSection s)=>Original(s)&&!string.IsNullOrWhiteSpace(s.English);
            return
            [
                new("Αρχαίο κείμενο",unique.Count(Original),all.Count),
                new("Ενότητες ΝΕ",unique.Count(Greek),all.Count),
                new("Ενότητες EN",unique.Count(English),all.Count),
                new("ΝΕ + EN",unique.Count(s=>Greek(s)&&English(s)),all.Count)
            ];
        }
    }

    public sealed record ProgressMetric(string Label,int Completed,int Total)
    {
        public bool Known=>Total>0&&Completed>=0&&Completed<=Total;
        private double Ratio=>Known?(double)Completed/Total:0;
        // A non-complete value must not round up to a misleading 100%.
        public string Percent=>!Known?"—":(Math.Floor(Ratio*1000)/1000).ToString("P1",System.Globalization.CultureInfo.GetCultureInfo("el-GR"));
        public string Counts=>Known?$"{Completed:N0} / {Total:N0}":"Μη διαθέσιμο";
        public string AccessibleLabel=>$"{Label}: {Percent} · {Counts}";
        public System.Windows.Media.Geometry Ring
        {
            get
            {
                if(Ratio<=0)return System.Windows.Media.Geometry.Empty;
                var center=new Point(24,24);
                if(Ratio>=1)return new System.Windows.Media.EllipseGeometry(center,21,21);
                double angle=2*Math.PI*Ratio;
                var figure=new System.Windows.Media.PathFigure {StartPoint=new Point(24,3)};
                figure.Segments.Add(new System.Windows.Media.ArcSegment(
                    new Point(24+21*Math.Sin(angle),24-21*Math.Cos(angle)),
                    new Size(21,21),0,Ratio>0.5,System.Windows.Media.SweepDirection.Clockwise,true));
                return new System.Windows.Media.PathGeometry([figure]);
            }
        }
    }

    public string PageCaption=>_filtered.Count==0?"Κανένα αποτέλεσμα":$"{_page*PageSize+1}–{Math.Min((_page+1)*PageSize,_filtered.Count)} από {_filtered.Count} έργα";
    private int PageCount=>Math.Max(1,(_filtered.Count+PageSize-1)/PageSize);
    public WorkRecord? SelectedWork
    {
        get=>_selectedWork;
        set
        {
            if(ReferenceEquals(_selectedWork,value))return;
            if(value!=null&&value.EditorialSeries!=SelectedSeries)ChangeSeries(value.EditorialSeries);
            var previous=_selectedWork;
            _selectedWork=value;
            if(previous!=null&&!PageItems.Contains(previous)){previous.CoverImage=null;previous.AuthorPortrait=null;previous.SeriesSeal=null;}
            if(value!=null)
            {
                try{_repository.PrepareCover(value);}
                catch(Exception ex) when(ex is System.IO.InvalidDataException or NotSupportedException or DllNotFoundException){} // the text still opens
            }
            Changed();Changed(nameof(ActiveTab));Changed(nameof(FavoriteLabel));Changed(nameof(SelectedTitle));Changed(nameof(SelectedAuthor));Changed(nameof(SelectedTitleUpper));Changed(nameof(SelectedAuthorUpper));Changed(nameof(SelectedWorkMeta));Changed(nameof(SelectedAuthorMeta));Changed(nameof(SelectionActionLabel));
            _detail=null;_sectionIndex=0;_preserveUnresolvedPosition=false;_selectedWorkUnique=false;_uniqueSectionRefs.Clear();ReadError="";
            _editionIndex=0;
            if(value!=null)
            {
                try
                {
                    _detail=_repository.ReadBook(value);
                    _selectedWorkUnique=_repository.Works.Count(w=>w.Id==value.Id)==1;
                    _uniqueSectionRefs=_detail.Sections.GroupBy(section=>section.Ref,StringComparer.Ordinal)
                        .Where(g=>!string.IsNullOrWhiteSpace(g.Key)&&g.Count()==1).Select(g=>g.Key).ToHashSet(StringComparer.Ordinal);
                    string saved=_state.PositionFor(value.Id);
                    if(!string.IsNullOrEmpty(saved))
                    {
                        var indices=_detail.Sections.Select((section,index)=>(section,index))
                            .Where(x=>x.section.Ref==saved).Take(2).ToArray();
                        if(_selectedWorkUnique&&indices.Length==1)_sectionIndex=indices[0].index;
                        else
                        {
                            _preserveUnresolvedPosition=true;
                            ReadError="Η αποθηκευμένη αναφορά δεν είναι μοναδική ή δεν υπάρχει. Διατηρήθηκε για έλεγχο· επιλέξτε έγκυρη ενότητα για νέα θέση.";
                        }
                    }
                }
                catch(Exception ex){ReadError="Δεν φορτώθηκε το βιβλίο: "+ex.Message;}
            }
            Changed(nameof(SelectedInstalledProgress));Changed(nameof(SourcesText));Changed(nameof(BackcoverText));Changed(nameof(BackcoverOne));Changed(nameof(BackcoverTwo));Changed(nameof(EditorNote));Changed(nameof(HasBackcover));Changed(nameof(SelectedPortrait));
            Changed(nameof(CanExport));Changed(nameof(RelatedWork));Changed(nameof(HasRelatedWork));
            Changed(nameof(BookEditionVisibility));
            Changed(nameof(BookEditionLabels));
            UpdateEdition();
            Changed(nameof(TableOfContents));
            Changed(nameof(TocSelectedIndex));
            Changed(nameof(ContentsHeading));
            RefreshSection();
        }
    }
    // Every work has a catalogued section list; the list is the authoritative TOC.
    public IReadOnlyList<ReadingSection> TableOfContents => _detail?.Sections ?? Array.Empty<ReadingSection>();
    public int TocSelectedIndex
    {
        get => _detail == null || _detail.Sections.Count == 0 ? -1 : _sectionIndex;
        set
        {
            if (_detail == null || value < 0 || value >= _detail.Sections.Count || value == _sectionIndex) return;
            _sectionIndex = value;
            AcceptExplicitPosition();
            RefreshSection();
        }
    }
    public string ContentsHeading => _detail == null ? "ΠΕΡΙΕΧΟΜΕΝΑ" : $"ΠΕΡΙΕΧΟΜΕΝΑ · {_detail.Sections.Count} ενότητες";
    public BookDetail? CurrentBook =>_detail;
    private int _editionIndex;
    private (WorkRecord Work, BookDetail Detail)? _edition;
    public Visibility BookEditionVisibility=>ThucydidesEditions.CountFor(SelectedWork?.Id)>0 && _detail!=null
        ?Visibility.Visible:Visibility.Collapsed;
    public IReadOnlyList<string> BookEditionLabels =>
        new[] { "Όλο το έργο" }.Concat(Enumerable.Range(1,ThucydidesEditions.CountFor(SelectedWork?.Id))
            .Select(volume=>ThucydidesEditions.VolumeName(volume))).ToArray();
    public int EditionIndex
    {
        get=>_editionIndex;
        set
        {
            if(value<0 || value>ThucydidesEditions.CountFor(SelectedWork?.Id) || value==_editionIndex)return;
            _editionIndex=value;
            UpdateEdition();
        }
    }
    private void UpdateEdition()
    {
        _edition=SelectedWork is { } work && _detail is { } detail && _editionIndex>0
            ?ThucydidesEditions.Create(work,detail,_editionIndex):null;
        Changed(nameof(EditionIndex));
        Changed(nameof(EditionWork));
        Changed(nameof(EditionBackcover));
    }
    public WorkRecord? EditionWork=>_edition?.Work??SelectedWork;
    public BookDetail? EditionDetail=>_edition?.Detail??_detail;
    public Hellenika.Desktop.Wpf.Views.BackcoverPrintData? EditionBackcover=>
        EditionWork is { } work && EditionDetail is { } detail ? new(work,detail):null;
    public ReadingSection? CurrentSection=>Current;
    public bool CanAnnotate=>_selectedWorkUnique&&Current is { } section&&_uniqueSectionRefs.Contains(section.Ref)&&!_preserveUnresolvedPosition;
    public string AnnotationIdentityWarning=>Current!=null&&!CanAnnotate?"Οι προσωπικές σημειώσεις και οι επισημάνσεις είναι ανενεργές μέχρι να επιλεγεί μοναδική, έγκυρη αναφορά.":"";
    public IReadOnlyList<ReadingHighlight> CurrentHighlights=>CanAnnotate&&SelectedWork is { } work&&Current is { } section?_state.HighlightsFor(work.Id,section.Ref):[];
    public string TextForLanguage(string language)=>language switch{"grc"=>Current?.Ancient??"","el"=>Current?.Modern??"","en"=>Current?.English??"",_=>""};
    public bool AddHighlight(string language,int start,int length,string quote,string color)
    {
        if(!CanAnnotate||SelectedWork is not { } work||Current is not { } section||length<=0||length>4000)return false;
        string text=TextForLanguage(language);
        if(start<0||start>text.Length||length>text.Length-start||text.Substring(start,length)!=quote||string.IsNullOrWhiteSpace(quote))return false;
        _state.AddHighlight(new(Guid.NewGuid().ToString("N"),work.Id,section.Ref,language,start,length,quote,color,AnnotationText.Fingerprint(text)));
        Changed(nameof(AnnotationCaption));return true;
    }
    public void RemoveHighlight(string id){if(!CanAnnotate||!CurrentHighlights.Any(h=>h.Id==id))return;_state.RemoveHighlight(id);Changed(nameof(AnnotationCaption));}
    public WorkRecord? RelatedWork=>UniqueWorkFor(SelectedWork?.RelatedWorkId);
    public bool HasRelatedWork=>RelatedWork!=null;
    public void OpenRelatedWork()
    {
        if(RelatedWork is not { } work)return;
        SelectedWork=work;OpenCurrentTab();
    }
    public void BrowseAuthor(string authorId)=>SelectAuthor(authorId);
    /// <summary>Saves the typed note and any buffered reading position. False when something could not be written.</summary>
    public bool PersistState(){bool note=CommitNote();return _state.Flush()&&note;}
    internal ReaderPanelLayout15 PanelLayout15=>_state.PanelLayout15;
    internal void SetPanelLayout15(ReaderPanelLayout15 layout)=>_state.SetPanelLayout15(layout);
    internal IReadOnlyList<NamedReaderLayout15> NamedLayouts15=>_state.NamedLayouts15;
    internal bool StoreNamedLayout15(string name,ReaderPanelLayout15 layout,bool replaceExisting)=>_state.StoreNamedLayout15(name,layout,replaceExisting);
    internal bool RemoveNamedLayout15(string name)=>_state.RemoveNamedLayout15(name);
    public void ExportReaderSnapshot(string destination)
    {
        // CommitNote puts the current text in memory even if writing the live profile fails.
        CommitNote();
        _state.ExportSnapshot(destination);
    }
    private bool CommitNote()
    {
        if(!_noteDirty||_noteTarget is not { } target)return true;
        _noteDirty=false; // the store keeps the text even if the write fails, and Flush retries it
        return _state.SaveNote(target.Work,target.Section,_noteText);
    }
    public string ReadError {get=>_readError;private set{_readError=value;Changed();}}
    public string SelectedTitle=>SelectedWork?.Title??"Επιλέξτε ένα βιβλίο";
    public string SelectedAuthor=>SelectedWork?.AuthorName??"";
    public System.Windows.Media.Imaging.BitmapImage? SelectedPortrait=>SelectedWork==null?null:_repository.PortraitFor(SelectedWork);
    public string SourcesText=>_detail?.Sources.Count>0?string.Join("\n\n",_detail.Sources.Select(s=>s.Text)):"Δεν έχουν καταχωριστεί στοιχεία πηγής για αυτό το έργο.";
    public string BackcoverText=>_detail?.BackcoverParagraphs.Count>0?string.Join("\n\n",_detail.BackcoverParagraphs):"Δεν έχει καταχωριστεί ακόμη εξακριβωμένο οπισθόφυλλο για αυτό το έργο.";
    public string BackcoverOne=>_detail?.BackcoverParagraphs.FirstOrDefault()??"";
    public string BackcoverTwo=>_detail?.BackcoverParagraphs.Skip(1).FirstOrDefault()??"";
    public string SelectedTitleUpper=>GreekTypography.UpperTitle(SelectedTitle);
    public string SelectedAuthorUpper=>GreekTypography.UpperTitle(SelectedAuthor);
    public string SectionExplanation=>Current?.EditionExplanation??"";
    public bool HasBackcover=>_detail?.BackcoverParagraphs.Count>0;
    public string EditorNote=>_detail?.EditorialNote??"";
    public bool CanExport=>SelectedWork!=null && _detail!=null;
    public double ReaderFontSize{get=>_readerFontSize;set{if(!double.IsFinite(value))return;_readerFontSize=Math.Clamp(value,14,34);Changed();SavePosition();}}
    public string ReaderMode=>_mode;
    public string SectionCaption=>_detail==null||_detail.Sections.Count==0?"":$"{GreekTypography.UpperTitle(_detail.Sections[_sectionIndex].Label)} · {_sectionIndex+1}/{_detail.Sections.Count}";
    public double ReadingProgress=>_detail==null||_detail.Sections.Count==0?0:100.0*(_sectionIndex+1)/_detail.Sections.Count;
    public string ReadingPositionLabel=>$"Θέση στο έργο · {ReadingProgress:0}%";
    public string AnnotationCaption=>$"{CurrentHighlights.Count:N0} επισημάνσεις στην ενότητα · {BookmarkCountText} συνολικά";
    public string TranslationCaption=>Current==null?"":(Current.HasRecoveredSource?"Αρχαία: αποκατεστημένη ανάγνωση · ":"")+$"Νέα ελληνικά: {Availability(Current.Modern,Current.ModernDraft)} · English: {Availability(Current.English,Current.EnglishDraft)}";
    private static string Availability(string text,bool draft)=>string.IsNullOrWhiteSpace(text)?"εκκρεμεί":draft?"πρόχειρη":"διαθέσιμα";
    private const string DraftSuffix=" · ΠΡΟΧΕΙΡΗ (χωρίς φιλολογικό έλεγχο)";
    private string ModernHeader=>"Νεοελληνική απόδοση"+(Current is { ModernDraft:true } s&&!string.IsNullOrWhiteSpace(s.Modern)?DraftSuffix:"");
    private string EnglishHeader=>"English translation"+(Current is { EnglishDraft:true } s&&!string.IsNullOrWhiteSpace(s.English)?" · DRAFT (unreviewed)":"");
    public string ThirdHeader=>EnglishHeader;
    public string LeftHeader=>_mode switch{"Νέα ελληνικά"=>ModernHeader,"English"=>EnglishHeader,_=>Current is { HasRecoveredSource:true }?"Αποκατεστημένη ανάγνωση · ΠΡΟΧΕΙΡΗ":"Αρχαίο πρωτότυπο"};
    public string RightHeader=>_mode=="Παράλληλα · English"?EnglishHeader:ModernHeader;
    public bool IsTriple=>_mode=="Τρεις γλώσσες";
    public Visibility RightVisibility=>IsTriple||_mode.StartsWith("Παράλληλα",StringComparison.Ordinal)?Visibility.Visible:Visibility.Collapsed;
    public GridLength RightColumnWidth=>RightVisibility==Visibility.Visible?new GridLength(1,GridUnitType.Star):new GridLength(0);
    public Visibility ThirdVisibility=>IsTriple?Visibility.Visible:Visibility.Collapsed;
    public GridLength ThirdColumnWidth=>IsTriple?new GridLength(1,GridUnitType.Star):new GridLength(0);
    public string ThirdText=>Available(Current?.English,"Δεν υπάρχει αγγλική απόδοση αυτής της ενότητας.");
    public string SpeechText(bool english)=>english?Current?.English??"":Current?.Modern??"";
    private ReadingSection? Current=>_detail!=null&&_detail.Sections.Count>0?_detail.Sections[_sectionIndex]:null;
    public string LeftText=>_mode switch
    {
        "Νέα ελληνικά"=>Available(Current?.Modern,"Δεν έχει μεταφραστεί στα νέα ελληνικά η συγκεκριμένη ενότητα."),
        "English"=>Available(Current?.English,"Δεν υπάρχει ενσωματωμένη αγγλική απόδοση γι' αυτή την ενότητα."),
        _=>Current?.Ancient??""
    };
    public string RightText=>_mode=="Παράλληλα · English"
        ?Available(Current?.English,"Δεν υπάρχει αγγλική απόδοση αυτής της ενότητας.")
        :Available(Current?.Modern,"Δεν έχει μεταφραστεί στα νέα ελληνικά η συγκεκριμένη ενότητα.");
    private static string Available(string? text,string missing)=>string.IsNullOrWhiteSpace(text)?"["+missing+"]":text;
    public string BookmarkButtonLabel=>CanAnnotate&&Current!=null&&SelectedWork!=null&&_state.IsBookmarked(SelectedWork.Id,Current.Ref)?"Αφαίρεση σελιδοδείκτη":"Σελιδοδείκτης";
    public string BookmarkCountText=>$"{_state.BookmarkCount} σελιδοδείκτες";
    public string NoteText {get=>_noteText;set{if(!CanAnnotate||_noteText==value)return;_noteText=value;_noteDirty=true;Changed();}}
    public string FindText {get=>_findText;set{_findText=value;Changed();CommandManager.InvalidateRequerySuggested();}}
    public string FindStatus {get=>_findStatus;private set{_findStatus=value;Changed();}}

    private void SetMode(string mode){_mode=mode;Changed(nameof(ReaderMode));RefreshSection();}
    private void SavePosition()
    {
        if(_preserveUnresolvedPosition||!_selectedWorkUnique||SelectedWork is not { } work||
           Current is not { } section||!_uniqueSectionRefs.Contains(section.Ref))return;
        _state.SavePosition(work.Id,section.Ref,_mode,_readerFontSize);
    }
    private void AcceptExplicitPosition()
    {
        if(!_preserveUnresolvedPosition||!_selectedWorkUnique||Current is not { } section||
           !_uniqueSectionRefs.Contains(section.Ref))return;
        _preserveUnresolvedPosition=false;
        ReadError="";
    }
    private void RefreshSection()
    {
        CommitNote();
        _noteTarget=CanAnnotate&&SelectedWork!=null && Current!=null?(SelectedWork.Id,Current.Ref):null;
        _noteText=_noteTarget is { } target?_state.GetNote(target.Work,target.Section):"";
        _noteDirty=false;Changed(nameof(NoteText));Changed(nameof(CanAnnotate));Changed(nameof(AnnotationIdentityWarning));Changed(nameof(FavoriteLabel));
        Changed(nameof(TocSelectedIndex));
        Changed(nameof(SectionCaption));Changed(nameof(ReadingProgress));Changed(nameof(ReadingPositionLabel));Changed(nameof(AnnotationCaption));Changed(nameof(TranslationCaption));Changed(nameof(SectionExplanation));Changed(nameof(LeftHeader));Changed(nameof(LeftText));Changed(nameof(RightHeader));Changed(nameof(RightText));Changed(nameof(RightVisibility));Changed(nameof(RightColumnWidth));Changed(nameof(IsTriple));Changed(nameof(ThirdVisibility));Changed(nameof(ThirdColumnWidth));Changed(nameof(ThirdText));Changed(nameof(ThirdHeader));
        Changed(nameof(BookmarkButtonLabel));Changed(nameof(BookmarkCountText));Changed(nameof(AnnotationCaption));
        SavePosition();CommandManager.InvalidateRequerySuggested();
    }
    private void ChangeSection(int delta)
    {
        if(_detail==null)return;
        int next=Math.Clamp(_sectionIndex+delta,0,Math.Max(0,_detail.Sections.Count-1));
        bool changed=next!=_sectionIndex;
        _sectionIndex=next;if(changed)AcceptExplicitPosition();RefreshSection();
    }
    private void ToggleBookmark()
    {
        if(!CanAnnotate||SelectedWork==null||Current==null)return;
        _state.ToggleBookmark(SelectedWork.Id,Current.Ref);
        Changed(nameof(BookmarkButtonLabel));Changed(nameof(BookmarkCountText));Changed(nameof(AnnotationCaption));
        if(_bookmarksOnly) RefreshFilter();
    }
    private void SaveNote()
    {
        if(!CanAnnotate||SelectedWork==null||Current==null)return;
        _noteDirty=false;
        FindStatus=_state.SaveNote(SelectedWork.Id,Current.Ref,NoteText)?"Η σημείωση αποθηκεύτηκε τοπικά.":"Η σημείωση ΔΕΝ αποθηκεύτηκε.";
    }
    /// <summary>A match to highlight: reading column (0 = left), first character and length.</summary>
    public event Action<int,int,int>? FindHit;
    private (string Query,string Mode,ReadingSection Section,int Pane,int End)? _found;
    private string[] PaneLanguages=>_mode switch
    {
        "Αρχαίο"=>["grc"],"Νέα ελληνικά"=>["el"],"English"=>["en"],
        "Παράλληλα · English"=>["grc","en"],"Τρεις γλώσσες"=>["grc","el","en"],_=>["grc","el"]
    };
    public sealed record ReaderSearchResult(int SectionIndex,string Section,string Language,string Excerpt)
    {
        public string WorkId {get;init;}="";
        public string SectionRef {get;init;}="";
        public string Caption=>$"{Section} · {Language} — {Excerpt}";
    }
    public IReadOnlyList<ReaderSearchResult> FindAllInWork(string query,int limit=300)
    {
        if(_detail==null||string.IsNullOrWhiteSpace(query))return [];
        query=query.Trim();limit=Math.Clamp(limit,1,300);
        var results=new List<ReaderSearchResult>();
        for(int i=0;i<_detail.Sections.Count;i++)
        {
            var section=_detail.Sections[i];
            foreach(var pair in new[]{("Αρχαίο",section.Ancient),("Νέα ελληνικά",section.Modern),("English",section.English),("Τίτλος",section.Label)})
            {
                int at=TextSearch.Find(pair.Item2,query,0,out int length);
                if(at<0)continue;
                int start=Math.Max(0,at-45),end=Math.Min(pair.Item2.Length,at+Math.Max(length,100));
                string excerpt=(start>0?"…":"")+pair.Item2[start..end]+(end<pair.Item2.Length?"…":"");
                results.Add(new(i,section.Label,pair.Item1,excerpt){WorkId=SelectedWork?.Id??"",SectionRef=section.Ref});
                if(results.Count>=limit)return results;
            }
        }
        return results;
    }
    public bool TryNavigateSearchResult(ReaderSearchResult result)=>TryNavigateReference(result.WorkId,result.SectionRef);

    // In-work results use the same live-language match resolver as library
    // results. Title hits navigate the locus without inventing a text offset.
    internal bool TryOpenWorkSearchResult(ReaderSearchResult result,string query,
        out (int Pane,int Start,int Length)? position)
    {
        position=null;
        if(SelectedWork?.Id!=result.WorkId||string.IsNullOrWhiteSpace(query))return false;
        if(result.Language=="Τίτλος")
        {
            var sections=_detail?.Sections.Where(s=>s.Ref==result.SectionRef).Take(2).ToArray();
            if(sections==null||sections.Length!=1||TextSearch.Find(sections[0].Label,query,0,out _)<0)return false;
            if(!TryNavigateReference(result.WorkId,result.SectionRef))return false;
            FindStatus="Εύρημα στον τίτλο · "+SectionCaption;
            return true;
        }
        string language=CorpusScanner15.LanguageCode(result.Language);
        if(!TryNavigateCorpusHit(new CorpusScanner15.Hit(result.WorkId,result.SectionRef,language,result.Caption),query,false,out var hit))return false;
        position=hit;FindStatus="Εύρημα στο έργο · "+SectionCaption;
        return true;
    }

    // Re-resolve the exact stable locus and language against the live edition,
    // before changing the reader. Never trust a cached excerpt or its offset.
    internal bool TryNavigateCorpusHit(CorpusScanner15.Hit hit,string query,bool wordMode,
        out (int Pane,int Start,int Length) position)
    {
        position=default;
        if(string.IsNullOrWhiteSpace(query)||string.IsNullOrWhiteSpace(hit.SectionRef)||
            hit.Language is not ("grc" or "el" or "en")||wordMode&&!App15WordIndex.IsWord(query))return false;
        var works=_repository.Works.Where(w=>w.Id==hit.WorkId).Take(2).ToArray();
        if(works.Length!=1)return false;
        var work=works[0];
        var book=ReferenceEquals(SelectedWork,work)?_detail:_repository.ReadBook(work);
        var matches=book?.Sections.Where(s=>s.Ref==hit.SectionRef).Take(2).ToArray();
        if(matches==null||matches.Length!=1)return false;
        var section=matches[0];
        string body=hit.Language switch{"grc"=>section.Ancient,"el"=>section.Modern,_=>section.English};
        if(CorpusScanner15.FindMatch(body,query,wordMode,out int beforeLength)<0||beforeLength<=0)return false;
        SelectedWork=work;
        if(!TryNavigateReference(hit.WorkId,hit.SectionRef))return false;
        if(!PaneLanguages.Contains(hit.Language,StringComparer.Ordinal))
            SetMode(hit.Language switch{"grc"=>"Αρχαίο","el"=>"Νέα ελληνικά",_=>"English"});
        int pane=Array.IndexOf(PaneLanguages,hit.Language);
        int start=CorpusScanner15.FindMatch(TextForLanguage(hit.Language),query,wordMode,out int length);
        if(pane<0||start<0||length<=0)return false;
        position=(pane,start,length);
        FindStatus=wordMode?"Ακριβής λέξη από τη βιβλιοθήκη · "+SectionCaption:
            "Εύρημα από τη βιβλιοθήκη · "+SectionCaption;
        return true;
    }
    public bool TryNavigateReference(string workId,string reference)
    {
        if(_detail==null||SelectedWork is not { } work||work.Id!=workId||
           !_selectedWorkUnique||!_uniqueSectionRefs.Contains(reference))return false;
        var matches=_detail.Sections.Select((section,index)=>(section,index))
            .Where(x=>x.section.Ref==reference).Take(2).ToArray();
        if(matches.Length!=1)return false;
        _sectionIndex=matches[0].index;
        AcceptExplicitPosition();
        RefreshSection();
        return true;
    }
    private void FindNext()
    {
        if(_detail==null||_detail.Sections.Count==0||string.IsNullOrWhiteSpace(FindText))return;
        // Continue after the previous match while the same text is still on screen.
        bool resume=_found is { } last&&last.Query==FindText&&last.Mode==_mode&&ReferenceEquals(last.Section,Current);
        if(ShowMatch(resume?_found!.Value.Pane:0,resume?_found!.Value.End:0))return;
        int count=_detail.Sections.Count,start=_sectionIndex;
        for(var step=1;step<=count;step++)
        {
            var index=(start+step)%count;
            var s=_detail.Sections[index];
            if(!(Matches(s.Ancient)||Matches(s.Modern)||Matches(s.English)||Matches(s.Label)))continue;
            if(index!=_sectionIndex){_sectionIndex=index;AcceptExplicitPosition();RefreshSection();}
            if(ShowMatch(0,0))return;
            _found=null;
            FindStatus=$"Βρέθηκε στην ενότητα {index+1}/{count}, σε τίτλο ή γλώσσα που δεν εμφανίζεται τώρα.";
            return;
        }
        _found=null;
        FindStatus="Δεν βρέθηκε στο επιλεγμένο έργο.";
    }
    private bool Matches(string text)=>TextSearch.Find(text,FindText,0,out _)>=0;
    private bool ShowMatch(int firstPane,int offset)
    {
        var languages=PaneLanguages;
        for(int pane=firstPane;pane<languages.Length;pane++)
        {
            int at=TextSearch.Find(TextForLanguage(languages[pane]),FindText,pane==firstPane?offset:0,out int length);
            if(at<0)continue;
            _found=(FindText,_mode,Current!,pane,at+Math.Max(1,length));
            FindStatus=$"Βρέθηκε στην ενότητα {_sectionIndex+1}/{_detail!.Sections.Count}.";
            FindHit?.Invoke(pane,at,length);
            return true;
        }
        return false;
    }
    private void ChangeView(bool authors)
    {
        _isAuthorView=authors;Changed(nameof(IsAuthorView));Changed(nameof(AuthorsVisibility));
        Changed(nameof(WorksVisibility));Changed(nameof(TilesVisibility));Changed(nameof(ListVisibility));Changed(nameof(LibraryHeader));
    }
    private void ShowAuthors()
    {
        _collectionFilter=null;_bookmarksOnly=false;_favoritesOnly=false;_authorFilter=null;_letterFilter=null;ChangeView(true);RefreshFilter();
    }
    private void SelectLetter(string? letter)
    {
        _letterFilter=letter;RefreshFilter();
    }
    private void SelectAuthor(string? author)
    {
        if(author!=null&&!_sortedWorks.Any(w=>w.AuthorId==author&&w.EditorialSeries==SelectedSeries))
        {
            var target=_sortedWorks.Where(w=>w.AuthorId==author)
                .OrderBy(w=>w.EditorialSeries==CatalogueSeries.Pending?1:0).FirstOrDefault();
            if(target!=null)ChangeSeries(target.EditorialSeries);
        }
        _collectionFilter=null;_bookmarksOnly=false;_favoritesOnly=false;_authorFilter=author;_letterFilter=null;ChangeView(false);RefreshFilter();
    }
    private void ShowBookmarkedWorks(){_collectionFilter=null;_bookmarksOnly=true;_favoritesOnly=false;_authorFilter=null;_letterFilter=null;ChangeView(false);RefreshFilter();}
    private void RefreshFilter()
    {
        IEnumerable<WorkRecord> q=_sortedWorks.Where(w=>w.EditorialSeries==SelectedSeries);
        if(!string.IsNullOrEmpty(_authorFilter))q=q.Where(w=>w.AuthorId==_authorFilter);
        if(_bookmarksOnly)q=q.Where(w=>_state.HasBookmarks(w.Id));
        if(_favoritesOnly)q=q.Where(w=>_state.IsFavorite(w.Id));
        if(_collectionFilter is { } collection)q=q.Where(w=>_state.CollectionContains(collection,w.Id));
        if(_genre!="Όλα τα είδη")q=q.Where(w=>string.Equals(w.Genre,_genre,StringComparison.OrdinalIgnoreCase));
        q=_coverage switch
        {
            "Νέα ελληνικά πλήρη"=>q.Where(w=>w.GreekTotal>0&&w.GreekTranslated==w.GreekTotal),
            "English πλήρη"=>q.Where(w=>w.EnglishTotal>0&&w.EnglishTranslated==w.EnglishTotal),
            "Και οι δύο πλήρεις"=>q.Where(w=>w.GreekTotal>0&&w.EnglishTotal>0&&w.GreekTranslated==w.GreekTotal&&w.EnglishTranslated==w.EnglishTotal),
            "Χωρίς πλήρεις μεταφράσεις"=>q.Where(w=>(w.GreekTotal<=0||w.GreekTranslated<w.GreekTotal)&&(w.EnglishTotal<=0||w.EnglishTranslated<w.EnglishTotal)),
            _=>q
        };
        var words=GreekAlphabet.Words(_query);
        if(words.Length>0)q=q.Where(w=>GreekAlphabet.HasAll(w.SearchKey,words));
        if(_letterFilter!=null&&!_isAuthorView)q=q.Where(w=>GreekAlphabet.StartsWith(w.Title,_letterFilter));
        _filtered=q.ToList();
        AuthorItems.Clear();
        if(_isAuthorView)
        {
            var authors=CurrentSeriesAuthors.AsEnumerable();
            if(_letterFilter!=null)authors=authors.Where(a=>GreekAlphabet.StartsWith(a.Name,_letterFilter));
            if(words.Length>0)authors=authors.Where(a=>GreekAlphabet.HasAll(GreekAlphabet.Key(a.Name),words));
            foreach(var a in authors)AuthorItems.Add(a);
        }
        Changed(nameof(AuthorCaption));_page=0;ShowPage();
    }
    private void ChangePage(int change){_page=Math.Clamp(_page+change,0,PageCount-1);ShowPage();}
    private void ShowPage()
    {
        var previous=PageItems.ToArray();
        PageItems.Clear();
        foreach(var old in previous)if(!ReferenceEquals(old,SelectedWork)){old.CoverImage=null;old.AuthorPortrait=null;old.SeriesSeal=null;}
        foreach(var work in _filtered.Skip(_page*PageSize).Take(PageSize))
        {
            try{_repository.PrepareCover(work);}catch(Exception ex) when(ex is System.IO.IOException or NotSupportedException or DllNotFoundException){/* artwork failure must not hide catalogue entry */}
            PageItems.Add(work);
        }
        Changed(nameof(PageCaption));CommandManager.InvalidateRequerySuggested();
    }
}
public sealed class RelayCommand(Action<object?> execute,Func<object?,bool>? canExecute=null):ICommand
{
    public bool CanExecute(object? p)=>canExecute?.Invoke(p)??true;
    public void Execute(object? p)=>execute(p);
    public event EventHandler? CanExecuteChanged { add=>CommandManager.RequerySuggested+=value;remove=>CommandManager.RequerySuggested-=value; }
}