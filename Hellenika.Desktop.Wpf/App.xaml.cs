using System.IO;
using System.Windows;
using System.Windows.Threading;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;
public partial class App : Application
{
    private SingleInstance? _instance;
    private bool _interactive; // smoke and verification runs must never wait on a dialog
    private bool _reporting;
    private static void UiTrace(string stage)
    {
        try {File.AppendAllText(Path.Combine(Path.GetTempPath(), "Hellenika-WPF-ui-trace.txt"), stage+Environment.NewLine);} catch{}
    }
    public App()
    {
        AppDomain.CurrentDomain.UnhandledException += (_,e)=>UiTrace("UNHANDLED: "+e.ExceptionObject);
        DispatcherUnhandledException += (_,e)=>
        {
            UiTrace("DISPATCHER: "+e.Exception);
            if(!_interactive){SaveReader();return;}
            e.Handled=true;
            if(_reporting)return;
            Fail(false,e.Exception);
        };
        SessionEnding += (_,_)=>SaveReader();
    }
    /// <summary>Saves what it can, tells the reader what happened and closes.</summary>
    private void Fail(bool starting,Exception error)
    {
        _reporting=true;
        SaveReader();
        bool logged=FailureReport.Log(starting?"startup":"unhandled",error);
        MessageBox.Show(FailureReport.Message(starting,error,logged),"Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Error);
        Shutdown(1);
    }
    private void SaveReader()
    {
        try {(MainWindow as MainWindow)?.SaveNow();}
        catch(Exception ex){UiTrace("SAVE: "+ex);}
    }
    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        ProfilePaths.CleanTestProfile();
        base.OnExit(e);
    }
    protected override void OnStartup(StartupEventArgs e)
    {
        #if HELLENIKA_INSTALLER_FIXTURE
        // Explicit installer test builds may run only existing isolated smoke and integrity checks.
        if(e.Args.Length!=1 || !(e.Args[0].StartsWith("--smoke-",StringComparison.Ordinal)
            || e.Args[0] is "--verify-corpus" or "--verify-production"))
        {
            Shutdown(10);
            return;
        }
        #endif
        // Setup-only playback: no corpus load, reader profile, or production updater.
        if(e.Args.Length==1&&e.Args[0]=="--play-preview-intro")
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{ApprovedIntro15.Play(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="el"?"greek":"english",automatic:true);}
            catch(Exception ex){UiTrace("INTRO: "+ex.Message);}
            Shutdown(0);
            return;
        }
        if(e.Args.Length==2&&e.Args[0]=="--audit-edition-visuals")
        {
            try { EditorialAudit.Run(Path.GetFullPath(e.Args[1]));Shutdown(0); }
            catch(Exception ex)
            {
                Directory.CreateDirectory(e.Args[1]);
                File.WriteAllText(Path.Combine(e.Args[1],"audit-error.txt"),ex.ToString());
                Shutdown(8);
            }
            return;
        }
        // A non-interactive integrity gate for Windows release builds.
        // Run: Hellenika.Desktop.Wpf.exe --verify-corpus
        if (e.Args.Any(x=>x.Equals("--verify-corpus",StringComparison.OrdinalIgnoreCase) || x.Equals("--verify-overlay",StringComparison.OrdinalIgnoreCase) || x.Equals("--verify-production",StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                if(e.Args.Any(x=>x.Equals("--verify-overlay",StringComparison.OrdinalIgnoreCase)) && !OverlayResources.IsOverlayAvailable)
                    throw new InvalidDataException("The real overlay is not accessible");
                using var resource=OverlayResources.OpenLibrary();
                using var repository=new LibraryRepository(resource);
                if(repository.Works.Count!=4067)throw new InvalidDataException("Incorrect work count");
                if(repository.Works[0].Id.StartsWith("ci-",StringComparison.Ordinal))
                {
                    var art=repository.CoverFor(repository.Works[0]);
                    if(art==null || art.PixelWidth!=16 || art.PixelHeight!=16)throw new InvalidDataException("WebP fixture decoding failed.");
                    using var a=OverlayResources.OpenManuscript(true);
                    using var b=OverlayResources.OpenManuscript(false);
                    if(a==null || b==null || !System.Security.Cryptography.SHA256.HashData(a).SequenceEqual(System.Security.Cryptography.SHA256.HashData(b)))
                        throw new InvalidDataException("Deduplicated manuscript alias failed.");
                }
                if(e.Args.Any(x=>x.Equals("--verify-production",StringComparison.OrdinalIgnoreCase)))
                {
                    if(!OverlayResources.IsAvailable || repository.Works.Any(w=>w.Id.StartsWith("ci-",StringComparison.Ordinal)))
                        throw new InvalidDataException("Production corpus required; fixture rejected.");
                    if(repository.IntegratedEnglishCount>0)
                    {
                        foreach(var id in new[]{"bdq-aa","bdq-ab"})
                        {
                            var work=repository.Works.Single(w=>w.Id==id);
                            var book=repository.ReadBook(work);
                            if(work.EnglishTranslated!=work.EnglishTotal || book.Sections.Any(s=>string.IsNullOrWhiteSpace(s.English)||!s.EnglishDraft||string.IsNullOrWhiteSpace(s.EnglishSource)))
                                throw new InvalidDataException("English draft coverage/source flags failed: "+id);
                        }
                    }
                    if(SourceBibliography.WorkCount==0 || SourceBibliography.ReferenceCount<11)
                        throw new InvalidDataException("Empty or incomplete source bibliography");
                    foreach(var id in new[]{"daw-ah","dam-aa","dam-ab"})
                    {
                        var bibliography=SourceBibliography.For(id);
                        var book=repository.ReadBook(repository.Works.Single(w=>w.Id==id));
                        if(bibliography.Count==0 || bibliography.Any(s=>!book.Sources.Contains(s)))
                            throw new InvalidDataException("Missing work source bibliography: "+id);
                        foreach(var mode in new[]{"Αρχαίο","Νέα ελληνικά","English","Παράλληλα"})
                            if(bibliography.Any(s=>!book.SourcesFor(mode).Contains(s)))
                                throw new InvalidDataException("Source bibliography absent from export mode: "+id+" "+mode);
                    }
                    var aristotle=repository.Works.First(w=>w.Id=="hgw-bg");
                    foreach(var sample in new[]{repository.Works[0],aristotle})
                    {
                        if(repository.CoverFor(sample)==null||sample.SeriesSeal==null)
                            throw new InvalidDataException("Missing production artwork: "+sample.Id);
                    }
                    foreach(bool volume in new[]{true,false})
                    {
                        using var pdf=OverlayResources.OpenManuscript(volume)??throw new InvalidDataException("Missing manuscript resource.");
                        var header=new byte[5];pdf.ReadExactly(header);
                        if(System.Text.Encoding.ASCII.GetString(header)!="%PDF-")throw new InvalidDataException("Invalid manuscript PDF.");
                    }
                }
                foreach(var work in repository.Works)
                {
                    var detail=repository.ReadBook(work);
                    if(detail.Sections.Count==0)throw new InvalidDataException("Empty edition: "+work.Id);
                    if(e.Args.Contains("--verify-production",StringComparer.OrdinalIgnoreCase))
                    {
                        var source=detail.Sections.Where(s=>!string.IsNullOrWhiteSpace(s.Ancient)).ToArray();
                        if(source.Length!=work.GreekTotal||source.Length!=work.EnglishTotal||source.Count(s=>!string.IsNullOrWhiteSpace(s.Modern))!=work.GreekTranslated||source.Count(s=>!string.IsNullOrWhiteSpace(s.English))!=work.EnglishTranslated)
                            throw new InvalidDataException("Translation coverage differs from catalog: "+work.Id);
                    }
                }
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-verify-success.txt"),
                    $"works={repository.Works.Count};overlay={OverlayResources.IsAvailable};translationPass={repository.TranslationPass};integratedTranslations={repository.IntegratedTranslationCount};el={repository.Works.Sum(w=>w.GreekTranslated)};en={repository.Works.Sum(w=>w.EnglishTranslated)};integratedEnglish={repository.IntegratedEnglishCount};bibliographyWorks={SourceBibliography.WorkCount};bibliographyReferences={SourceBibliography.ReferenceCount}");
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-verify-error.txt"),ex.ToString());
                Shutdown(1);
            }
            return;
        }
        if (e.Args.Any(x=>x.Equals("--smoke-toc",StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var stream=OverlayResources.OpenLibrary();
                using var repository=new LibraryRepository(stream);
                var work=repository.Works[0];
                var detail=repository.ReadBook(work);
                if(detail.Sections.Count==0)throw new InvalidDataException("Missing source sections");
                // The real main-view-model navigation is exercised with the same corpus.
                var vm=new ViewModels.MainViewModel(repository);
                vm.SelectedWork=work;
                if(vm.TableOfContents.Count!=detail.Sections.Count)
                    throw new InvalidDataException("Reader TOC does not match real source sections");
                vm.TocSelectedIndex=0;
                if(vm.TocSelectedIndex!=0)throw new InvalidDataException("TOC navigation failed");
                vm.PersistState();
                var folder=Path.Combine(Path.GetTempPath(),"Hellenika-Toc-Smoke-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                try
                {
                    foreach(var extension in new[]{"txt","html","epub","docx"})
                    {
                        string output=Path.Combine(folder,"toc."+extension);
                        ReadingExportService.Save(work,detail,"Αρχαίο",output);
                        if(!File.Exists(output)||new FileInfo(output).Length==0)
                            throw new InvalidDataException("Missing export: "+extension);
                        if(extension=="txt"||extension=="html")
                        {
                            string content=File.ReadAllText(output);
                            if(!content.Contains("ΠΕΡΙΕΧΟΜΕΝΑ"))throw new InvalidDataException("TOC heading missing in "+extension);
                            if(extension=="html" && !content.Contains("href='#section-00001'"))
                                throw new InvalidDataException("HTML section anchor missing");
                        }
                        else
                        {
                            using var zip=System.IO.Compression.ZipFile.OpenRead(output);
                            var name=extension=="epub"?"OEBPS/nav.xhtml":"word/document.xml";
                            var member=zip.GetEntry(name)??throw new InvalidDataException(name+" missing");
                            using var reader=new StreamReader(member.Open());
                            string content=reader.ReadToEnd();
                            if(extension=="epub"&&!content.Contains("book.xhtml#section-00001"))
                                throw new InvalidDataException("EPUB nav anchor missing");
                            if(extension=="docx"&&!content.Contains("sec_00001"))
                                throw new InvalidDataException("Word TOC bookmark missing");
                        }
                    }
                }
                finally {Directory.Delete(folder,true);}
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-toc-success.txt"),
                    $"TOC=OK;works={repository.Works.Count};sectionLabels={detail.Sections.Count};exports=4");
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-toc-error.txt"),ex.ToString());
                Shutdown(4);
            }
            return;
        }
        if (e.Args.Any(x=>x.Equals("--smoke-print",StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var doc=new System.Windows.Documents.FlowDocument(
                    new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run("ΔΟΚΙΜΗ ΕΚΤΥΠΩΣΗΣ · Ἑλληνικὴ Γραμματεία")))
                {PageHeight=842,PageWidth=595,PagePadding=new Thickness(30,54,30,75)};
                var paginator=new BookHeaderFooterPaginator(((System.Windows.Documents.IDocumentPaginatorSource)doc).DocumentPaginator,
                    "Ἀριστοτέλης","Περὶ Ψυχῆς","Σημειώσεις του χωρίου");
                paginator.ComputePageCount();
                var p=paginator.GetPage(0);
                if(p==System.Windows.Documents.DocumentPage.Missing||p.Visual==null)
                    throw new InvalidDataException("Print paginator failed");
                if(GreekAlphabet.Key("Ἀριστοτέλης")!="ΑΡΙΣΤΟΤΕΛΗΣ")
                    throw new InvalidDataException("Polytonic alphabet folding failed");
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-print-success.txt"),
                    "Paginator=OK;Alphabet=OK");
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-print-error.txt"),ex.ToString());
                Shutdown(3);
            }
            return;
        }
        if (e.Args.Any(x=>x.Equals("--smoke-a5",StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var resource=OverlayResources.OpenLibrary();
                using var repository=new LibraryRepository(resource);
                var work=repository.Works[0];var detail=repository.ReadBook(work);
                work.CoverImage??=repository.CoverFor(work);
                foreach(var mode in new[]{"Αρχαίο","Νέα ελληνικά","English","Παράλληλα · Νέα ελληνικά","Παράλληλα · English"})
                {
                    var book=A5BookPrintService.Build(work,detail,mode);
                    if(book.Pages.Count<4)throw new InvalidDataException("Insufficient printed A5 leaves in "+mode);
                    if(Math.Abs(book.DocumentPaginator.PageSize.Width-A5BookPrintService.Width)>0.1 ||
                       Math.Abs(book.DocumentPaginator.PageSize.Height-A5BookPrintService.Height)>0.1)
                        throw new InvalidDataException("Wrong ISO A5 dimensions in "+mode);
                    for(int index=0;index<book.Pages.Count;index++)
                    {
                        var page=book.DocumentPaginator.GetPage(index);
                        if(page==System.Windows.Documents.DocumentPage.Missing || page.Visual==null)
                            throw new InvalidDataException("Missing physical page");
                    }
                }
                string dir=Path.Combine(Path.GetTempPath(),"Hellenika-A5-Smoke-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                try
                {
                    var word=Path.Combine(dir,"a5.docx");var html=Path.Combine(dir,"a5.html");
                    ReadingExportService.Save(work,detail,"Παράλληλα · Νέα ελληνικά",word);
                    ReadingExportService.Save(work,detail,"Παράλληλα · Νέα ελληνικά",html);
                    using(var archive=System.IO.Compression.ZipFile.OpenRead(word))
                    {
                        using var sr=new StreamReader(archive.GetEntry("word/document.xml")!.Open());
                        var xml=sr.ReadToEnd();
                        if(!xml.Contains("w:w=\"8391\"") || !xml.Contains("w:h=\"11906\""))
                            throw new InvalidDataException("DOCX A5 margins missing");
                    }
                    if(!File.ReadAllText(html).Contains("size:148mm 210mm"))
                        throw new InvalidDataException("HTML A5 paper missing");
                }
                finally{Directory.Delete(dir,true);}
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-a5-success.txt"),"A5=OK;fiveModeExport=OK;parallelFacing=OK");
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-a5-error.txt"),ex.ToString());
                Shutdown(5);
            }
            return;
        }
        if (e.Args.Any(x=>x.Equals("--smoke-book-layout",StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                if(GreekTypography.UpperTitle("Ἑλληνικὴ Γραμματεία")!="ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ" ||
                   GreekTypography.UpperTitle("Περὶ ψυχῆς")!="ΠΕΡΙ ΨΥΧΗΣ")
                    throw new InvalidDataException("Accentless uppercase headings failed");
                SeriesCoverGuard.VerifyFixture();
                var work=new Models.WorkRecord {Id="layout-test",Title="Περὶ ψυχῆς",
                    AuthorName="Ἀριστοτέλης",AuthorId="test",Genre="Φιλοσοφία",Bundle="test"};
                var ancient=string.Join(" ",Enumerable.Repeat("ἀρχαῖος λόγος",460));
                var modern=string.Join(" ",Enumerable.Repeat("νεοελληνική απόδοση",460));
                var detail=new Models.BookDetail {
                  Sections=[new Models.ReadingSection {Ref="r1",Label="Ραψωδία 1",Ancient=ancient,Modern=modern},
                            new Models.ReadingSection {Ref="r2",Label="Ραψωδία 2",Ancient="Ἀρετή.",Modern="Αρετή."}],
                  BackcoverParagraphs=["Η πρώτη τεκμηριωμένη περίληψη της έκδοσης.","Η δεύτερη παράγραφος της περίληψης."]
                };
                int target=0;
                var document=A5BookPrintService.Build(work,detail,"Παράλληλα · Νέα ελληνικά",page=>target=page);
                if(document.Pages.Count<7)throw new InvalidDataException("The pagination has too few pages");
                var toc=document.Pages[2].Child;
                var buttons=toc.Children.OfType<System.Windows.Controls.Button>().ToList();
                if(buttons.Count<2)throw new InvalidDataException("No clickable TOC rows");
                buttons[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                if(target<4)throw new InvalidDataException("TOC click did not navigate to a physical leaf");
                var pageText=buttons[0].Content as System.Windows.Controls.Grid;
                if(pageText==null || !pageText.Children.OfType<System.Windows.Controls.TextBlock>().Any(t=>int.TryParse(t.Text,out int n)&&n==target))
                    throw new InvalidDataException("Page number in TOC does not match target");
                if(!document.Pages[^1].Child.Children.OfType<Views.BookBackcoverView>().Any())
                    throw new InvalidDataException("Printed back-cover is not the visual design");
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-book-layout-success.txt"),
                    $"TOC=clickable;page={target};pageCount={document.Pages.Count};backcover=illustrated;uppercase=unaccented");
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-book-layout-error.txt"),ex.ToString());
                Shutdown(6);
            }
            return;
        }
        if (e.Args.Contains("--smoke-reader",StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                using var repository=new LibraryRepository(OverlayResources.OpenLibrary());
                var vm=new ViewModels.MainViewModel(repository);
                var work=repository.Works.First();
                vm.SelectedWork=work; vm.TocSelectedIndex=0;
                if(!vm.CanExport||vm.CurrentSection==null)throw new InvalidDataException("Reader selection failed");
                vm.SearchText=work.Title;
                if(vm.PageItems.Count==0)throw new InvalidDataException("Search returned no matches");
                vm.SearchText="";
                vm.SetTripleCommand.Execute(null);
                if(!vm.IsTriple||vm.RightVisibility!=Visibility.Visible||vm.ThirdVisibility!=Visibility.Visible)throw new InvalidDataException("Triple reading failed");
                vm.OpenCurrentTab();
                if(!vm.OpenTabs.Contains(work))throw new InvalidDataException("Reader tab failed");
                // R4.1 replaced legacy glyph-prefixed labels with accessible Greek captions.
                // Verify both the UI state transition and the stored stable-ID flags below.
                string favoriteBefore=vm.FavoriteLabel,bookmarkBefore=vm.BookmarkButtonLabel;
                vm.ToggleFavoriteCommand.Execute(null);
                if(vm.FavoriteLabel==favoriteBefore||vm.FavoriteLabel!="Στα αγαπημένα")throw new InvalidDataException("Favorite failed");
                vm.ToggleBookmarkCommand.Execute(null);
                if(vm.BookmarkButtonLabel==bookmarkBefore||vm.BookmarkButtonLabel!="Αφαίρεση σελιδοδείκτη")throw new InvalidDataException("Bookmark failed");
                vm.NoteText="HELLENIKA CI note";vm.SaveNoteCommand.Execute(null);
                if(!vm.CreateCollection("CI collection")||!vm.ToggleCollectionWork("CI collection")||!vm.InCollection("CI collection"))throw new InvalidDataException("Collection failed");
                vm.ShowCollection("CI collection");
                if(vm.PageItems.Count!=1||vm.PageItems[0].Id!=work.Id)throw new InvalidDataException("Collection filter failed");
                if(!vm.PersistState())throw new InvalidDataException("Reader profile flush failed");
                var state=ReaderStateStore.Open();
                if(!state.IsFavorite(work.Id)||!state.IsBookmarked(work.Id,vm.CurrentSection!.Ref)||state.GetNote(work.Id,vm.CurrentSection!.Ref)!="HELLENIKA CI note")throw new InvalidDataException("Profile persistence failed");
                foreach(Services.ThemeMode mode in Enum.GetValues<Services.ThemeMode>())
                {ThemeManager.Apply(mode);if(ThemeManager.Load()!=mode)throw new InvalidDataException("Theme failed");}
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-reader-success.txt"),"Search=OK;Tabs=OK;Triple=OK;Favorites=OK;Bookmarks=OK;Notes=OK;Collections=OK;Themes=OK");
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-reader-error.txt"),ex.ToString());
                Shutdown(7);
            }
            return;
        }
        if(e.Args.Length==1&&e.Args[0]=="--smoke-real-passage")
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try
            {
                RealPassageEvidence15.Run(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-real-passage.json"));
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-real-passage-error.txt"),ex.ToString());
                Shutdown(12);
            }
            return;
        }
        if(e.Args.Length==1&&e.Args[0]=="--smoke-edition-evidence")
        {
            try
            {
                EditionEvidence15.Run();
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-edition-evidence-error.txt"),ex.ToString());
                Shutdown(11);
            }
            return;
        }
        if(e.Args.Length==1&&e.Args[0]=="--smoke-performance")
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try
            {
                PerformanceEvidence15.Run(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-performance.json"));
                Shutdown(0);
            }
            catch(Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-performance-error.txt"),ex.ToString());
                Shutdown(9);
            }
            return;
        }
        if (e.Args.Any(x=>x.Equals("--smoke-ui",StringComparison.OrdinalIgnoreCase)))
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            UiTrace("entered --smoke-ui");
            try
            {
                UiTrace("before ctor");
                var main=new MainWindow();
                long ctorMs=clock.ElapsedMilliseconds;
                UiTrace("after ctor");
                MainWindow=main;
                main.Show();
                long showMs=clock.ElapsedMilliseconds;
                using var process=System.Diagnostics.Process.GetCurrentProcess();
                var cpuAtShow=process.TotalProcessorTime;
                long observationStart=clock.ElapsedMilliseconds;
                UiTrace("after Show");
                var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(1200) };
                timer.Tick+=(_,_)=>
                {
                    timer.Stop();
                    UiTrace("timer firing");
                    try
                    {
                        using var measured=System.Diagnostics.Process.GetCurrentProcess();
                        measured.Refresh();
                        var startupReceipt=new
                        {
                            scope="native UI smoke; process-local timings, not OS cold startup",
                            constructorMs=ctorMs,showCompletedMs=showMs,
                            dispatcherObservationMs=clock.ElapsedMilliseconds-observationStart,
                            observedCpuMs=(measured.TotalProcessorTime-cpuAtShow).TotalMilliseconds,
                            workingSetBytes=measured.WorkingSet64,privateBytes=measured.PrivateMemorySize64,
                            handles=measured.HandleCount,threads=measured.Threads.Count
                        };
                        File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-ui-performance.json"),
                            System.Text.Json.JsonSerializer.Serialize(startupReceipt));
                        if (!main.IsLoaded || !main.IsVisible) throw new InvalidOperationException("Window failed to load");
                        ReleaseUpdateWindow.VerifyContract();
                        main.VerifyApp15Chrome();
                        main.VerifySelectionCard15();
                        string? visualFolder=Environment.GetEnvironmentVariable("HELLENIKA_UI_EVIDENCE_DIR");
                        if(!string.IsNullOrWhiteSpace(visualFolder))
                            main.CaptureVisualEvidence15(visualFolder,"01-catalogue-wide.png");
                        main.VerifyCatalogueHeight15(visualFolder);
                        var readerHeight=main.ReaderHeightAtMinimumSize();
                        if(!string.IsNullOrWhiteSpace(visualFolder))
                            main.CaptureVisualEvidence15(visualFolder,"02-reader-compact-triple.png");
                        main.VerifyPanelLayout15(visualFolder);
                        main.VerifyKeyboardRegions15(visualFolder);
                        if(!string.IsNullOrWhiteSpace(visualFolder))
                        {
                            main.CaptureThemeMatrix15(visualFolder);
                            main.CaptureSpecializedDialogs15(visualFolder);
                        }
                        if (readerHeight<180) throw new InvalidOperationException($"Reader text is only {readerHeight:0} px high at the minimum window size");
                        UiTrace($"reader height at minimum size: {readerHeight:0}");
                        File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-ui-success.txt"),
                            $"App15Chrome=OK;ReaderHeight={readerHeight:0};WindowLoaded={main.IsLoaded};Title={main.Title};Overlay={OverlayResources.IsAvailable};elapsedMs={clock.ElapsedMilliseconds};workingSetBytes={Environment.WorkingSet};managedBytes={GC.GetTotalMemory(false)}");
                        main.Close();
                        UiTrace("window closed");
                        Shutdown(0);
                    }
                    catch(Exception ex)
                    {
                        File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-ui-error.txt"),ex.ToString());
                        Shutdown(2);
                    }
                };
                timer.Start();
            }
            catch(Exception ex)
            {
                UiTrace("caught startup: "+ex);
                File.WriteAllText(Path.Combine(Path.GetTempPath(),"Hellenika-WPF-ui-error.txt"),ex.ToString());
                Shutdown(2);
            }
            return;
        }
        _instance=new SingleInstance();
        if(!_instance.IsFirst)
        {
            // The stable and preview executables can have the same process name.
            // Do not activate a possibly unrelated stable window.
            MessageBox.Show("Η έκδοση 1.5 είναι ήδη ανοιχτή.","Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Information);
            Shutdown(0);
            return;
        }
        base.OnStartup(e);
        _interactive=true;
        try
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            var presentation=StartupPresentation15.Load();
            if(presentation.ShouldPlayAtStartup)
            {
                // Load the reader's reduced-motion preference before showing media.
                ThemeManager.Load();
                try
                {
                    bool completed=ApprovedIntro15.Play(presentation.IntroLanguage,automatic:true,volume:presentation.IntroVolume,muted:presentation.IntroMuted);
                    if(completed&&presentation.EffectiveMode=="once")
                    {
                        presentation.RecordCompletedPlayback(true);
                        presentation.Save();
                    }
                }
                catch(Exception ex){UiTrace("INTRO: "+ex.Message);}
            }
            var splash=StartupPresentation15.ShowSplash(presentation);
            try{var window=new MainWindow();MainWindow=window;window.Show();}finally{splash?.Close();}
            ShutdownMode=ShutdownMode.OnMainWindowClose;
        }
        catch(Exception ex){Fail(true,ex);}
    }
}