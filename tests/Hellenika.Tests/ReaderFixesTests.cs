using System.IO;
using System.IO.Compression;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.ViewModels;
using Xunit;

namespace Hellenika.Tests;

/// <summary>Search, in-work find, artwork, export structure, failure reports and release pinning.</summary>
public sealed class ReaderFixesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("HellenikaTests-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Theory]
    [InlineData("Αριστοτέλης Ψυχής", "soul")]
    [InlineData("ψυχης αριστοτελης", "soul")]
    [InlineData("πλατων πολιτεια", "republic")]
    [InlineData("Republic Plato", "republic")]
    public void EveryWordOfASearchMayComeFromAnyField(string query, string expected)
    {
        using var repository = Library();
        var model = Model(repository);
        model.SearchText = query;
        Assert.Equal(expected, Assert.Single(model.PageItems).Id);
    }

    [Fact]
    public void LatinTitlesFollowTheGreekOnesAndBracketsAreIgnored()
    {
        using var repository = Library();
        var model = Model(repository);
        Assert.Equal(new[] { "soul", "republic", "brackets", "latin" }, model.PageItems.Select(w => w.Id));
        Assert.True(GreekAlphabet.StartsWith("〈Φ〉ιλόπολις", "Φ"));
        Assert.Equal("ΨΥΧΗΣ ΤΩ ΛΟΓΩ", GreekAlphabet.Key("ψυχῆς τῷ λόγῳ"));
    }

    [Fact]
    public void FindStepsThroughEveryMatchOnScreen()
    {
        using var repository = Library();
        var model = Model(repository);
        model.SelectedWork = repository.Works.Single(w => w.Id == "soul");
        model.SetParallelCommand.Execute(null);
        var hits = new List<(int Section, int Pane, string Text)>();
        model.FindHit += (pane, start, length) => hits.Add((model.TocSelectedIndex, pane,
            (pane == 0 ? model.LeftText : model.RightText).Substring(start, length)));

        model.FindText = "αρετη";
        for (int i = 0; i < 4; i++) model.FindNextCommand.Execute(null);

        // Two in the ancient text, one in the translation, then round to the first again.
        Assert.Equal(new[] { (0, 0, "ἀρετὴ"), (0, 0, "ἀρετή"), (0, 1, "αρετή"), (0, 0, "ἀρετὴ") }, hits);
    }

    [Fact]
    public void ConcordanceCountsAllOccurrencesEvenWithNoDisplayedRows()
    {
        using var repository=Library();
        var book=repository.ReadBook(repository.Works.Single(w=>w.Id=="soul"));
        var result=ReferenceTools.Scan(book,"αρετη",0);
        Assert.Empty(result.Hits);
        Assert.Equal(1,result.Sections);
        Assert.Equal(2,result.Occurrences);
        using var cancelled=new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(()=>ReferenceTools.Scan(book,"αρετη",250,cancelled.Token));
    }

    [Fact]
    public void CorpusHitOpensExactLanguageAndPreservesCompatibleMode()
    {
        using var repository=Library();
        var model=Model(repository);
        model.SelectedWork=repository.Works.Single(w=>w.Id=="soul");
        model.SetAncientCommand.Execute(null);
        var english=new CorpusScanner15.Hit("soul","2","en","cached caption is not authoritative");
        Assert.True(model.TryNavigateCorpusHit(english,"virtue",true,out var hit));
        Assert.Equal("English",model.ReaderMode);
        Assert.Equal("2",model.CurrentSection!.Ref);
        Assert.Equal((0,0,6),hit);
        model.SetTripleCommand.Execute(null);
        Assert.True(model.TryNavigateCorpusHit(english,"virtue",true,out hit));
        Assert.Equal("Τρεις γλώσσες",model.ReaderMode);
        Assert.Equal((2,0,6),hit);
    }

    [Fact]
    public void StaleOrNonExactCorpusHitCannotChangeReadingPosition()
    {
        using var repository=Library();
        var model=Model(repository);
        model.SelectedWork=repository.Works.Single(w=>w.Id=="soul");
        model.SetAncientCommand.Execute(null);
        string before=model.CurrentSection!.Ref;
        var other=new CorpusScanner15.Hit("republic","2","en","stale");
        Assert.False(model.TryNavigateCorpusHit(other,"virt",true,out _));
        Assert.False(model.TryNavigateCorpusHit(other with{SectionRef="missing"},"virtue",true,out _));
        Assert.False(model.TryNavigateCorpusHit(other with{Language="unknown"},"virtue",true,out _));
        Assert.Equal("soul",model.SelectedWork!.Id);
        Assert.Equal(before,model.CurrentSection!.Ref);
        Assert.Equal("Αρχαίο",model.ReaderMode);
        Assert.True(model.TryNavigateCorpusHit(other,"virt",false,out var hit));
        Assert.Equal((0,0,4),hit);
        Assert.Equal("republic",model.SelectedWork!.Id);
    }

    [Fact]
    public void InWorkSearchOpensActualLanguageAndRejectsStaleHits()
    {
        using var repository=Library();
        var model=Model(repository);
        model.SelectedWork=repository.Works.Single(w=>w.Id=="soul");
        model.SetAncientCommand.Execute(null);
        var result=Assert.Single(model.FindAllInWork("virtue"),r=>r.Language=="English");
        Assert.True(model.TryOpenWorkSearchResult(result,"virtue",out var position));
        Assert.Equal("English",model.ReaderMode);
        Assert.Equal((0,0,6),position!.Value);
        Assert.Equal("2",model.CurrentSection!.Ref);
        Assert.False(model.TryOpenWorkSearchResult(result,"missing",out _));
        Assert.False(model.TryOpenWorkSearchResult(result with{WorkId="republic"},"virtue",out _));
        Assert.Equal("soul",model.SelectedWork!.Id);
        Assert.Equal("2",model.CurrentSection!.Ref);
    }

    [Fact]
    public void FindSaysWhenTheMatchIsInAHiddenLanguage()
    {
        using var repository = Library();
        var model = Model(repository);
        model.SelectedWork = repository.Works.Single(w => w.Id == "soul");
        model.SetAncientCommand.Execute(null);
        int hits = 0;
        model.FindHit += (_, _, _) => hits++;

        model.FindText = "virtue";
        model.FindNextCommand.Execute(null);
        Assert.Equal(1, model.TocSelectedIndex);
        Assert.Equal(0, hits);
        Assert.Contains("δεν εμφανίζεται", model.FindStatus);

        model.FindText = "ανυπαρκτο";
        model.FindNextCommand.Execute(null);
        Assert.Contains("Δεν βρέθηκε", model.FindStatus);
    }

    [Fact]
    public void AWorkOpenedFromOutsideThePageGetsItsCover() => OnUiThread(() =>
    {
        using var repository = Library();
        var model = Model(repository);
        model.SearchText = "Πολιτεία";
        var hidden = repository.Works.Single(w => w.Id == "latin");
        hidden.SeriesSeal = null;
        model.SelectedWork = hidden;
        Assert.Same(SeriesCoverAssets.Emblem,hidden.SeriesSeal);
        Assert.Null(hidden.CoverImage);
        Assert.Null(hidden.AuthorPortrait);
    });

    [Fact]
    public void GammaCoverDoesNotDecodeHistoricalScene() => OnUiThread(() =>
    {
        using var repository=Library(corruptHistoricalScene:true);
        var model=Model(repository);
        foreach(var work in model.PageItems)
        {
            Assert.Same(SeriesCoverAssets.Emblem,work.SeriesSeal);
            Assert.Null(work.CoverImage);
            Assert.Null(work.AuthorPortrait);
        }
        var selected=repository.Works.Single(w=>w.Id=="soul");
        model.SelectedWork=selected;
        repository.PrepareCover(selected);
        Assert.Same(SeriesCoverAssets.Emblem,selected.SeriesSeal);
        Assert.NotEmpty(CoverArtworkExport.Front(selected));
        Assert.Null(selected.CoverImage);
    });

    [Theory]
    [InlineData("Αρχαίο", "grc")]
    [InlineData("Νέα ελληνικά", "el")]
    [InlineData("English", "en")]
    [InlineData("Παράλληλα · English", "grc,en")]
    public void EpubNamesTheLanguagesOfItsText(string mode, string languages) => OnUiThread(() =>
    {
        var package = XDocument.Parse(ExportPart(mode, "epub", "OEBPS/content.opf"));
        XNamespace dc = "http://purl.org/dc/elements/1.1/";
        Assert.Equal(languages.Split(','), package.Descendants(dc + "language").Select(e => e.Value));
        var book = XDocument.Parse(ExportPart(mode, "epub", "OEBPS/book.xhtml"));
        Assert.Contains(book.Descendants(), e => (string?)e.Attribute(XNamespace.Xml + "lang") == languages.Split(',')[0]);
        // The surrounding headings and navigation are Greek even when the
        // text section uses English or Ancient Greek.
        Assert.Equal("el",(string?)book.Root!.Attribute(XNamespace.Xml+"lang"));
        var nav=XDocument.Parse(ExportPart(mode,"epub","OEBPS/nav.xhtml"));
        Assert.Equal("el",(string?)nav.Root!.Attribute(XNamespace.Xml+"lang"));
    });

    [Fact]
    public void WordExportHasRealHeadings() => OnUiThread(() =>
    {
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var styles = XDocument.Parse(ExportPart("Παράλληλα", "docx", "word/styles.xml"));
        var defined = styles.Descendants(w + "style").Select(s => (string)s.Attribute(w + "styleId")!).ToArray();
        var document = XDocument.Parse(ExportPart("Παράλληλα", "docx", "word/document.xml"));
        var used = document.Descendants(w + "pStyle").Select(s => (string)s.Attribute(w + "val")!).ToArray();
        Assert.Subset(defined.ToHashSet(), used.ToHashSet());
        Assert.Contains("Title", used);
        Assert.Contains("Heading2", used);
        // Contents and two source sections; the last face is a full-page picture.
        Assert.True(used.Count(s => s == "Heading1") >= 3);
        XNamespace wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
        Assert.Equal(2,document.Descendants(wp+"anchor").Count());
        Assert.All(document.Descendants(wp+"anchor"),a=>Assert.Equal("page",(string?)a.Element(wp+"positionH")?.Attribute("relativeFrom")));
        Assert.Equal(3,document.Descendants(w+"sectPr").Count());
        // The paragraph properties must come first, or Word reports the file as damaged.
        Assert.All(document.Descendants(w + "pPr"), p => Assert.Same(p, p.Parent!.Elements().First()));
    });

    [Fact]
    public void ThePrintedRunningHeadKeepsApostrophesAndAmpersands() => OnUiThread(() =>
    {
        var html = Export("Αρχαίο", "html", path => File.ReadAllText(path));
        var head = Regex.Match(html, "@top-center\\{content:\"(.*?)\";font").Groups[1].Value;
        Assert.Contains("'", head);
        Assert.Contains("&", head);
        Assert.DoesNotContain("&#", head);
        Assert.DoesNotContain("&amp;", head);
        Assert.DoesNotContain("<", head);
    });

    [Fact]
    public void AStartupFailureIsExplainedAndLogged()
    {
        var log = Path.Combine(_folder, "errors.log");
        var error = new InvalidDataException("broken archive");
        Assert.True(FailureReport.Log("startup", error, log));
        Assert.Contains("broken archive", File.ReadAllText(log));
        var message = FailureReport.Message(true, error, true);
        Assert.Contains("δεδομένα της βιβλιοθήκης", message);
        Assert.Contains("broken archive", message);
    }

    [Fact]
    public void ADamagedLibraryFileIsDetected()
    {
        var data = new MemoryStream(Encoding.ASCII.GetBytes("abc"));
        const string abc = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        Assert.True(DataIntegrity.Matches(data, abc));
        Assert.Equal(0, data.Position);
        Assert.False(DataIntegrity.Matches(new MemoryStream(Encoding.ASCII.GetBytes("abd")), abc));
    }

    [Theory]
    [InlineData("data/consolidated-manifest.json")]
    [InlineData("installer/HELLENIKA.iss")]
    public void TheApplicationAndTheReleaseFilesPinTheSameData(string file)
    {
        var text = File.ReadAllText(Path.Combine(Root(), file));
        Assert.Contains(DataIntegrity.CorpusSha256, text);
        Assert.Contains(DataIntegrity.ManuscriptASha256, text);
    }

    [Fact]
    public void EveryWorkflowActionIsPinnedToACommit()
    {
        var uses = Directory.GetFiles(Path.Combine(Root(), ".github", "workflows"), "*.yml")
            .SelectMany(File.ReadAllLines).Where(l => l.TrimStart().TrimStart('-').TrimStart().StartsWith("uses:")).ToArray();
        Assert.NotEmpty(uses);
        Assert.All(uses, line => Assert.Matches("@[0-9a-f]{40}( |$)", line));
    }

    [Fact]
    public void CollectionCopyAndRenamePreserveIndependentMembershipAndPersist()
    {
        var path=Path.Combine(_folder,"collections.json");
        var state=ReaderStateStore.Open(path);
        Assert.True(state.CreateCollection("Αρχική"));
        Assert.True(state.ToggleCollectionWork("Αρχική","book"));
        Assert.True(state.CopyCollection("Αρχική","Αντίγραφο",false));
        Assert.False(state.CopyCollection("Αρχική","Αντίγραφο",true));
        Assert.True(state.ToggleCollectionWork("Αντίγραφο","book"));
        Assert.True(state.CollectionContains("Αρχική","book"));
        Assert.False(state.CollectionContains("Αντίγραφο","book"));
        Assert.True(state.CopyCollection("Αρχική","Μετονομασία",true));
        var reopened=ReaderStateStore.Open(path);
        Assert.DoesNotContain("Αρχική",reopened.CollectionNames);
        Assert.True(reopened.CollectionContains("Μετονομασία","book"));
        Assert.False(reopened.CollectionContains("Αντίγραφο","book"));
    }

    [Fact]
    public void StaleReaderCannotOverwriteNewerNotes()
    {
        var path = Path.Combine(_folder, "reader.json");
        var first = ReaderStateStore.Open(path);
        var second = ReaderStateStore.Open(path);
        Assert.True(first.SaveNote("book", "1", "first"));
        Assert.False(second.SaveNote("book", "1", "stale"));
        Assert.True(second.HasUnsavedChanges);
        Assert.NotEmpty(second.SaveError);
        Assert.Equal("first", ReaderStateStore.Open(path).GetNote("book", "1"));
        Assert.True(first.SaveNote("book", "1", "updated"));
        Assert.Equal("updated", ReaderStateStore.Open(path).GetNote("book", "1"));
    }

    [Fact]
    public void RecoveryCannotRenamePrimaryWhileAnotherWriterOwnsLease()
    {
        var path = Path.Combine(_folder, "reader-recovery.json");
        File.WriteAllText(path, "{broken");
        using (var lease = new FileStream(path+".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var reader=ReaderStateStore.Open(path);
            Assert.NotEmpty(reader.LoadWarning);
            Assert.False(reader.SaveNote("book","1","unsaved"));
            Assert.Equal("{broken",File.ReadAllText(path));
            Assert.Empty(Directory.GetFiles(_folder,"*.damaged-*"));
        }
        var recovered=ReaderStateStore.Open(path);
        Assert.NotEmpty(recovered.LoadWarning);
        Assert.True(recovered.SaveNote("book","1","new"));
    }

    [Fact]
    public void OversizeProfileIsNotRenamedOrOverwritten()
    {
        var path = Path.Combine(_folder, "huge.json");
        using (var stream = File.Create(path)) stream.SetLength(16L * 1024 * 1024 + 1);
        var reader = ReaderStateStore.Open(path);
        Assert.NotEmpty(reader.LoadWarning);
        Assert.False(reader.SaveNote("book", "1", "new"));
        Assert.Equal(16L * 1024 * 1024 + 1, new FileInfo(path).Length);
        Assert.Empty(Directory.GetFiles(_folder, "*.damaged-*"));
    }

    private static string Root()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            if (Directory.Exists(Path.Combine(folder.FullName, ".github"))) return folder.FullName;
        throw new DirectoryNotFoundException("Repository root not found.");
    }

    private MainViewModel Model(LibraryRepository repository) =>
        new(repository, ReaderStateStore.Open(Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".json")));

    private string ExportPart(string mode, string format, string part) => Export(mode, format, path =>
    {
        using var zip = ZipFile.OpenRead(path);
        using var reader = new StreamReader(zip.GetEntry(part)!.Open());
        return reader.ReadToEnd();
    });

    private string Export(string mode, string format, Func<string, string> read)
    {
        using var repository = Library();
        var work = repository.Works.Single(w => w.Id == "soul");
        var path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + "." + format);
        ReadingExportService.Save(work, repository.ReadBook(work), mode, path);
        return read(path);
    }

    private static void OnUiThread(Action test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { test(); }
            catch (Exception ex) { failure = ex; }
            finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    [Fact]
    public void EditorialSeriesSeparatesAncientMedievalAndPendingWorks() => OnUiThread(() =>
    {
        using var repository=Library(includeMedieval:true);
        var model=Model(repository);
        Assert.Equal(3,repository.Works.Count);
        Assert.Equal("hgw-bq",Assert.Single(model.PageItems).Id);
        Assert.Equal(1,model.TotalWorkCount);
        Assert.Equal(1,Assert.Single(model.CurrentSeriesAuthors).WorkCount);
        var wholeLibraryCaption=model.InstalledLibraryCaption;
        Assert.Contains("3",wholeLibraryCaption);
        var ancientAuthors=model.CurrentSeriesAuthors;
        model.SelectedSeries=CatalogueSeries.Medieval;
        Assert.Equal("ttc-aa",Assert.Single(model.PageItems).Id);
        Assert.Equal("ΜΕΣΑΙΩΝΙΚΗ ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ",model.SelectedWork!.SeriesHeading);
        Assert.Equal(model.SelectedWork.SeriesHeading,new Hellenika.Desktop.Wpf.Views.BackcoverPrintData(model.SelectedWork,repository.ReadBook(model.SelectedWork)).SeriesHeading);
        model.SelectedSeries=CatalogueSeries.Pending;
        Assert.Equal("hgw-aa",Assert.Single(model.PageItems).Id);
        Assert.Equal(1,model.TotalWorkCount);
        Assert.Equal(1,Assert.Single(model.CurrentSeriesAuthors).WorkCount);
        Assert.Equal(wholeLibraryCaption,model.InstalledLibraryCaption);
        Assert.Equal("ΕΡΓΟ ΥΠΟ ΕΞΑΚΡΙΒΩΣΗ",model.SelectedWork!.SeriesHeading);
        model.SelectedSeries=CatalogueSeries.Ancient;
        Assert.Equal("hgw-bq",Assert.Single(model.PageItems).Id);
        Assert.Same(ancientAuthors,model.CurrentSeriesAuthors);
        Assert.Equal(wholeLibraryCaption,model.InstalledLibraryCaption);
        Assert.Equal(CatalogueSeries.Pending,CatalogueSeries.ForWork("hgw","ttc-aa"));
        Assert.Equal(CatalogueSeries.Pending,CatalogueSeries.ForWork("ttc","unknown"));
    });

    private static LibraryRepository Library(bool corruptHistoricalScene=false,bool includeMedieval=false)
    {
        var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            void Add(string name, string json)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(json);
            }
            if(!includeMedieval)Add("catalog.json", """
                {"authors":{"ar":{"name":"Ἀριστοτέλης"},"pl":{"name":"Πλάτων ὁ Ἀθηναῖος"}},
                 "works":[{"id":"latin","author":"pl","title":"Dogmatic Poems","bundle":"b"},
                          {"id":"republic","author":"pl","title":"Πολιτεία","en":"Republic Plato","bundle":"b"},
                          {"id":"soul","author":"ar","title":"Περὶ Ψυχῆς & τ' \"ἄλλα\" <α>","bundle":"b"},
                          {"id":"brackets","author":"pl","title":"〈Ὑπὲρ τοῦ λέγειν〉","bundle":"b"}]}
                """);
            if(includeMedieval)
            {
                Add("catalog.json", """
                    {"authors":{"hgw":{"name":"Ἀριστοτέλης"},"ttc":{"name":"Ἰωάννης Ἀργυρόπουλος"}},
                     "works":[{"id":"hgw-bq","author":"hgw","title":"Περὶ ποιητικῆς","bundle":"b"},
                              {"id":"hgw-aa","author":"hgw","title":"Φυσικὰ προβλήματα","bundle":"b"},
                              {"id":"ttc-aa","author":"ttc","title":"Προλεγόμενα","bundle":"b"}]}
                    """);
            }
            Add("cover-designs.json", "{}");
            Add("editions/b.json", """
                {"sections":[{"ref":"1","label":"Α","grc":"ἀρετὴ καὶ ἀρετή"},{"ref":"2","label":"Β","grc":"λόγος"}],
                 "directGreek":{"sections":{"1":[{"text":"η αρετή"}],"2":[{"text":"ο λόγος"}]}},
                 "views":{"en":[{"ref":"1","en":"excellence"},{"ref":"2","en":"virtue"}]}}
                """);
            using var art = zip.CreateEntry("art/lyceum.jpg").Open();
            art.Write(corruptHistoricalScene?new byte[]{0,1,2}:Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="));
        }
        memory.Position = 0;
        return new LibraryRepository(memory, includeEmbeddedTranslations: false);
    }
}
