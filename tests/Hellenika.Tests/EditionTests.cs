using System.IO;
using System.IO.Compression;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Windows.Documents;
using System.Windows.Threading;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.ViewModels;
using Xunit;

namespace Hellenika.Tests;

/// <summary>Credits, draft notices and A5 pagination, on a synthetic edition.</summary>
public sealed class EditionTests
{

    [Fact]
    public void R4EmblemAndBothPortraitLayoutsRenderWithoutApplication() => OnUiThread(() =>
    {
        var image=SeriesCoverAssets.Emblem;
        Assert.True(image.IsFrozen);
        Assert.Equal(256,image.PixelWidth);
        Assert.Equal(256,image.PixelHeight);
        SeriesCoverGuard.VerifyFixture();
    });

    [Fact]
    public void PrinterTicketMustConfirmA5Portrait()
    {
        var a5=new System.Printing.PageMediaSize(System.Printing.PageMediaSizeName.ISOA5);
        Assert.True(Hellenika.Desktop.Wpf.MainWindow.IsA5Portrait15(a5,System.Printing.PageOrientation.Portrait));
        Assert.False(Hellenika.Desktop.Wpf.MainWindow.IsA5Portrait15(a5,System.Printing.PageOrientation.Landscape));
        Assert.False(Hellenika.Desktop.Wpf.MainWindow.IsA5Portrait15(a5,null));
        Assert.False(Hellenika.Desktop.Wpf.MainWindow.IsA5Portrait15(null,System.Printing.PageOrientation.Portrait));
        Assert.False(Hellenika.Desktop.Wpf.MainWindow.IsA5Portrait15(new System.Printing.PageMediaSize(System.Printing.PageMediaSizeName.ISOA4),System.Printing.PageOrientation.Portrait));
        Assert.True(Hellenika.Desktop.Wpf.MainWindow.IsA5Portrait15(new System.Printing.PageMediaSize(A5BookPrintService.Width,A5BookPrintService.Height),System.Printing.PageOrientation.Portrait));
    }

    [Fact]
    public void RecoveredEnglishCarriesHistoricalCredit()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("""
            {"source_provenance":{"kind":"historical_translation","translator":"Richard C. Jebb",
            "credit":"Perseus Digital Library, Tufts University","source_url":"https://example.org/source",
            "source_blob":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","source_card":"1",
            "license":"CC BY-SA 4.0","license_url":"https://creativecommons.org/licenses/by-sa/4.0/",
            "alignment":"matching card"}}
            """);
        var credit = TranslationDeltaOverlay.HistoricalEnglishCredit(doc.RootElement);
        Assert.NotNull(credit);
        var detail = new BookDetail { Sources = new[] { credit! } };
        Assert.Contains("Richard C. Jebb", detail.SourcesText("English"));
        Assert.Contains("CC BY-SA 4.0", detail.SourcesText("English"));
        Assert.Contains("https://example.org/source", detail.SourcesText("English"));
        Assert.DoesNotContain("Richard C. Jebb", detail.SourcesText("Αρχαίο"));
        using var plain = System.Text.Json.JsonDocument.Parse("{}");
        Assert.Null(TranslationDeltaOverlay.HistoricalEnglishCredit(plain.RootElement));
        using var invalid = System.Text.Json.JsonDocument.Parse("""{"source_provenance":{"kind":"historical_translation"}}""");
        Assert.Throws<InvalidDataException>(() => TranslationDeltaOverlay.HistoricalEnglishCredit(invalid.RootElement));
    }

    [Fact]
    public void TheCorpusCreditsAndDraftMarksAreRead()
    {
        using var repository = Library();
        var detail = repository.ReadBook(repository.Works[0]);

        Assert.Equal(new[] { "grc", "el", "en" }, detail.Sources.Select(s => s.Language));
        Assert.Contains("CC BY-SA 4.0", detail.SourcesText("Αρχαίο"));
        Assert.DoesNotContain("EnglishLicence", detail.SourcesText("Αρχαίο"));
        Assert.Contains("EnglishLicence", detail.SourcesText("Παράλληλα · English"));
        Assert.DoesNotContain("ModernLicence", detail.SourcesText("Παράλληλα · English"));
        Assert.Contains("ModernLicence", detail.SourcesText("Παράλληλα"));
        Assert.Contains("ModernLicence", detail.SourcesText("Νέα ελληνικά"));

        Assert.True(detail.Sections[0].ModernDraft);
        Assert.True(detail.Sections[0].EnglishDraft);
        Assert.False(detail.Sections[1].ModernDraft);
        Assert.False(detail.Sections[1].EnglishDraft);
    }

    [Fact]
    public void TheReaderSaysThatATranslationIsADraft()
    {
        using var repository = Library();
        var folder = Path.Combine(Path.GetTempPath(), "HellenikaTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var model = new MainViewModel(repository, ReaderStateStore.Open(Path.Combine(folder, "state.json")));
            model.SetTripleCommand.Execute(null);
            Assert.Contains("ΠΡΟΧΕΙΡΗ", model.RightHeader);
            Assert.Contains("DRAFT", model.ThirdHeader);
            Assert.Contains("πρόχειρη", model.TranslationCaption);
            Assert.Contains("CC BY-SA 4.0", model.SourcesText);
            model.TocSelectedIndex = 1;
            Assert.DoesNotContain("ΠΡΟΧΕΙΡΗ", model.RightHeader);
            Assert.DoesNotContain("DRAFT", model.ThirdHeader);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData("txt", null)]
    [InlineData("html", null)]
    [InlineData("epub", "OEBPS/book.xhtml")]
    [InlineData("docx", "word/document.xml")]
    public void EveryExportCarriesCreditsAndDraftNotices(string format, string? part) => OnUiThread(() =>
    {
        using var repository = Library();
        var work = repository.Works[0];
        var path = Path.Combine(Path.GetTempPath(), "HellenikaTests-" + Guid.NewGuid().ToString("N") + "." + format);
        try
        {
            ReadingExportService.Save(work, repository.ReadBook(work), "English", path);
            string content;
            if (part == null) content = File.ReadAllText(path);
            else
            {
                using var zip = ZipFile.OpenRead(path);
                using var reader = new StreamReader(zip.GetEntry(part)!.Open());
                content = reader.ReadToEnd();
                System.Xml.Linq.XDocument.Parse(content);
            }
            Assert.Contains("CC BY-SA 4.0", content);
            Assert.Contains("EnglishLicence", content);
            Assert.Contains("https://example.org/original", content);
            Assert.Contains("not philologically reviewed", content);
        }
        finally { File.Delete(path); }
    });

    [Fact]
    public void ProjectionMemoizesBundleHashButKeepsWorkIdentityAndCancellation()
    {
        using var repository=Library();
        var first=repository.Works[0];
        var second=new WorkRecord{Id="w1",Title="Other",AuthorId="a",AuthorName="Α",Genre="",Bundle=first.Bundle};
        string one=repository.SearchProjectionKey(first,CancellationToken.None);
        string two=repository.SearchProjectionKey(second,CancellationToken.None);
        Assert.NotEqual(one,two);
        Assert.Equal(one,repository.SearchProjectionKey(first,CancellationToken.None));
        Assert.Equal(1,repository.EditionFingerprintCount);
        var a=System.Text.Json.JsonSerializer.Deserialize<string[]>(one)!;
        var b=System.Text.Json.JsonSerializer.Deserialize<string[]>(two)!;
        Assert.Equal(a[3],b[3]);
        using var cancel=new CancellationTokenSource();
        cancel.Cancel();
        Assert.Throws<OperationCanceledException>(()=>repository.SearchProjectionKey(first,cancel.Token));
    }

    [Fact]
    public void RecoveredReadingIsExplicitButRawTextOffsetsStayUnchanged()=>OnUiThread(()=>
    {
        var section=new ReadingSection{Ref="1",Label="1",Ancient="ἀρετή",Modern="αρετή",English="virtue",
            ModernDraft=true,EnglishDraft=true,SourceRecoveryNote="Αρχική ανάγνωση / Original reading: ἀρετ\nhttps://example.org/recovery"};
        Assert.Equal("ἀρετή",section.Ancient);
        Assert.True(section.HasRecoveredSource);
        Assert.StartsWith(ReadingSection.SourceRecoveryNotice,section.AncientForEdition);
        Assert.Contains("Αρχική ανάγνωση",section.EditionExplanation);
        Assert.Contains("εκκρεμεί ανεξάρτητος",SourceBibliography.TranslationStatus(section));
        var ordinary=new ReadingSection{Ancient="λόγος"};
        Assert.Equal(ordinary.Ancient,ordinary.AncientForEdition);
        Assert.Empty(ordinary.EditionExplanation);
        var work=new WorkRecord{Id="recovery-fixture",Title="Δοκιμή",AuthorName="Α",AuthorId="a",Genre="",Bundle="b"};
        var book=new BookDetail{Sections=[section]};
        foreach(string mode in new[]{"Αρχαίο","Νέα ελληνικά","English","Παράλληλα · Νέα ελληνικά","Παράλληλα · English"})
        {
            var plan=A5BookPrintService.Build(work,book,mode);
            string body=string.Join(" ",plan.Pages.Select(p=>p.Child.Tag).OfType<A5BookPrintService.LeafInfo>().Select(p=>p.Body));
            Assert.Contains("Αποκατεστημένη ανάγνωση",body);
            Assert.Contains("Original reading",body);
            Assert.Contains("https://example.org/recovery",body);
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".txt");
            try
            {
                ReadingExportService.Save(work,book,mode,path);
                string txt=File.ReadAllText(path);
                Assert.Contains(ReadingSection.SourceRecoveryNotice,txt);
                Assert.Contains(section.SourceRecoveryNote,txt);
            }
            finally{File.Delete(path);}
        }
    });

    [Fact]
    public void BibliographyMatchesOnlyExportedPassages()
    {
        var credit=new SourceCredit("grc","Κριτική έκδοση","Edition","","https://example.org/edition","","");
        var references=new SourceBibliography.Reference[]{
            new("abc-de",credit,["1","2"],"first.json"),
            new("abc-de",credit,["1","3"],"second.json"),
            new("abc-de",credit,["4"],"excluded.json"),
            new("abc-de",credit,[],"unknown.json"),
            new("xyz-ab",credit,["1"],"other-work.json")
        };
        var exported=new[]{new ReadingSection{Ref="1",Ancient="λόγος"}};
        var rows=SourceBibliography.EditionAppendix("abc-de",exported,references);
        Assert.Equal(2,rows.Length);
        Assert.Contains("όχι ενεργές πηγές",rows[0]);
        Assert.Contains("HELLENIKA: abc-de / 1",rows[1]);
        Assert.Contains("first.json; second.json",rows[1]);
        Assert.DoesNotContain("excluded.json",rows[1]);
        Assert.DoesNotContain("unknown.json",rows[1]);
        Assert.DoesNotContain("other-work.json",rows[1]);
        Assert.Empty(SourceBibliography.EditionAppendix("abc-de",Array.Empty<ReadingSection>(),references));
    }

    [Theory]
    [InlineData("txt",null)]
    [InlineData("html",null)]
    [InlineData("epub","OEBPS/book.xhtml")]
    [InlineData("docx","word/document.xml")]
    public void EditionExportsCarryActualScopedBibliography(string format,string? part)=>OnUiThread(()=>
    {
        // Synthetic text, actual recorded bibliography.
        var work=new WorkRecord{Id="daw-ah",Title="Δοκιμή",AuthorName="Α",AuthorId="a",Genre="",Bundle="b"};
        var detail=new BookDetail{Sections=[
            new ReadingSection{Ref="26",Label="26",Ancient="λόγος",Modern="λόγος",ModernDraft=true},
            new ReadingSection{Ref="27",Label="27",Ancient="ἄλλος λόγος"}
        ],Sources=[new SourceCredit("grc","Ενεργή πηγή","Source","TestLicence","https://example.org/original","","")]};
        string path=Path.Combine(Path.GetTempPath(),"HellenikaBibliography-"+Guid.NewGuid().ToString("N")+"."+format);
        try
        {
            ReadingExportService.Save(work,detail,"Νέα ελληνικά",path);
            string content;
            if(part==null)content=File.ReadAllText(path);
            else
            {
                using var zip=ZipFile.OpenRead(path);
                using var reader=new StreamReader(zip.GetEntry(part)!.Open());
                content=reader.ReadToEnd();
                System.Xml.Linq.XDocument.Parse(content);
            }
            Assert.Contains(SourceBibliography.EditionAppendixHeading,content);
            // A5 pagination can split a line into multiple runs; join visible text.
            if(format=="docx")
                content=string.Join(" ",System.Xml.Linq.XDocument.Parse(content).Descendants().Where(x=>x.Name.LocalName=="t").Select(x=>x.Value));
            Assert.Contains("HELLENIKA: daw-ah / 26",content);
            Assert.DoesNotContain("HELLENIKA: daw-ah / 26, 27",content);
            Assert.Contains("TestLicence",content);
            Assert.Contains("Πρόχειρη μετάφραση",content);
        }
        finally{File.Delete(path);}
    });

    [Fact]
    public void SharedA5PlanContainsBibliographyBeforeBackcover()=>OnUiThread(()=>
    {
        var work=new WorkRecord{Id="daw-ah",Title="Δοκιμή",AuthorName="Α",AuthorId="a",Genre="",Bundle="b"};
        var detail=new BookDetail{Sections=[new ReadingSection{Ref="26",Label="26",Ancient="λόγος"}]};
        var plan=A5BookPrintService.Build(work,detail,"Αρχαίο");
        var appendix=plan.Pages.Select(p=>p.Child.Tag).OfType<A5BookPrintService.LeafInfo>()
            .Where(p=>p.Label==SourceBibliography.EditionAppendixHeading).ToArray();
        Assert.NotEmpty(appendix);
        Assert.Contains("HELLENIKA: daw-ah / 26",string.Join(" ",appendix.Select(p=>p.Body)));
        Assert.Equal("backcover",plan.Pages[plan.Pages.Count-1].Child.Tag);
    });

    [Fact]
    public void PaginationKeepsEveryWordAndTheSlicedBuildGivesTheSameBook() => OnUiThread(() =>
    {
        var words = Enumerable.Range(0, 6000).Select(i => "λέξη" + i).ToArray();
        var work = new WorkRecord { Id = "t", Title = "Τ", AuthorName = "Α", AuthorId = "a", Genre = "", Bundle = "b" };
        var detail = new BookDetail { Sections = [new ReadingSection { Ref = "1", Label = "1", Ancient = string.Join(" ", words) }] };

        var direct = A5BookPrintService.Build(work, detail, "Αρχαίο");
        var printed = direct.Pages.SelectMany(p => p.Child.Children.OfType<System.Windows.Controls.TextBlock>())
            .SelectMany(t => t.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Where(w => w.StartsWith("λέξη", StringComparison.Ordinal)).ToArray();
        Assert.Equal(words, printed);

        var sliced = Run(A5BookPrintService.BuildAsync(work, detail, "Αρχαίο", null, null, CancellationToken.None));
        Assert.Equal(direct.Pages.Count, sliced.Pages.Count);
    });

    [Fact]
    public void ACancelledBuildStops() => OnUiThread(() =>
    {
        var work = new WorkRecord { Id = "t", Title = "Τ", AuthorName = "Α", AuthorId = "a", Genre = "", Bundle = "b" };
        var sections = Enumerable.Range(0, 400).Select(i => new ReadingSection { Ref = i.ToString(), Label = "s", Ancient = "λόγος" }).ToArray();
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            Run(A5BookPrintService.BuildAsync(work, new BookDetail { Sections = sections }, "Αρχαίο", null, null, cancel.Token)));
    });

    private static FixedDocument Run(Task<FixedDocument> task)
    {
        var frame = new DispatcherFrame();
        task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
        Dispatcher.PushFrame(frame);
        return task.GetAwaiter().GetResult();
    }

    /// <summary>WPF elements need a single-threaded apartment with a dispatcher.</summary>
    [Fact]
    public void PrintPageRangeKeepsOnlyTheChosenPages() => OnUiThread(() =>
    {
        var document = new System.Windows.Documents.FlowDocument { PageWidth = 200, PageHeight = 200, ColumnWidth = 200 };
        for (var i = 0; i < 60; i++)
            document.Blocks.Add(new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run("γραμμή " + i)));
        var all = ((System.Windows.Documents.IDocumentPaginatorSource)document).DocumentPaginator;
        all.ComputePageCount();
        Assert.True(all.PageCount > 3);
        Assert.Equal(2, new Hellenika.Desktop.Wpf.MainWindow.PageRangePaginator15(all, 2, 3).PageCount);
        Assert.Equal(all.PageCount - 1, new Hellenika.Desktop.Wpf.MainWindow.PageRangePaginator15(all, 2, all.PageCount + 9).PageCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Hellenika.Desktop.Wpf.MainWindow.PageRangePaginator15(all, all.PageCount + 1, all.PageCount + 2));
    });

    private static void OnUiThread(Action test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                test();
            }
            catch (Exception ex) { failure = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static LibraryRepository Library()
    {
        var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            void Add(string name, string json)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(json);
            }
            Add("catalog.json", """{"authors":{"a":{"name":"Α"}},"works":[{"id":"w0","author":"a","title":"Α","bundle":"b"}]}""");
            Add("cover-designs.json", "{}");
            Add("editions/b.json", """
                {"original":{"label":"Witness","license":"CC BY-SA 4.0","url":"https://example.org/original","licenseUrl":"https://creativecommons.org/licenses/by-sa/4.0/"},
                 "translations":{"el":{"label":"Απόδοση","license":"ModernLicence"},"en":{"label":"Rendering","license":"EnglishLicence"}},
                 "sections":[{"ref":"1","grc":"α"},{"ref":"2","grc":"β"}],
                 "directGreek":{"sections":{"1":[{"text":"ένα","status":"TRANSLATED_DRAFT_UNREVIEWED"}],"2":[{"text":"δύο"}]}},
                 "views":{"en":[{"ref":"1","en":"one","status":"TRANSLATED_DRAFT_UNREVIEWED"},{"ref":"2","en":"two"}]}}
                """);
        }
        memory.Position = 0;
        return new LibraryRepository(memory, includeEmbeddedTranslations: false);
    }
}
