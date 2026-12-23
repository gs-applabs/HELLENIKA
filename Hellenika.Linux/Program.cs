using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Linux;

internal static class Program
{
    internal static string? Screenshot;

    [STAThread]
    public static int Main(string[] args)
    {
        int smoke = Array.IndexOf(args, "--smoke-core");
        // An optional second argument keeps the sample PDF for visual inspection.
        if (smoke >= 0) return Smoke(smoke + 1 < args.Length ? Path.GetFullPath(args[smoke + 1]) : null);
        int shot = Array.IndexOf(args, "--smoke-screenshot");
        if (shot >= 0 && shot + 1 < args.Length) Screenshot = Path.GetFullPath(args[shot + 1]);
        return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }

    // Headless check of the shipped payload: corpus, embedded translations, search.
    private static int Smoke(string? keepPdf)
    {
        try
        {
            using var repository = new LibraryRepository(OverlayResources.OpenLibrary());
            if (repository.Works.Count < 4000) throw new InvalidDataException("Incomplete catalogue");
            var work = repository.Works.First(w => w.GreekTranslated > 0 && repository.HasInstalledEdition(w));
            var book = repository.ReadBook(work);
            if (!book.Sections.Any(s => s.Ancient.Length > 0 && s.Modern.Length > 0)) throw new InvalidDataException("No readable translation: " + work.Id);
            var found = CorpusScanner15.Scan(repository, ProfilePaths.SearchIndex, "μῆνιν", false,
                w => w.AuthorName == work.AuthorName, _ => true, CancellationToken.None);
            if (found.Failed > 0) throw new InvalidDataException("Search failed on " + found.Failed + " editions");
            using var pdf = new MemoryStream();
            int pages = PdfBook.Write(pdf, work.AuthorName, work.Title,
                book.Sections.Take(20).SelectMany(s => new[] { (s.Label, s.Ancient), (s.Label, s.Modern) }));
            if (pages < 1 || pdf.Length < 1000 || pdf.GetBuffer()[0] != (byte)'%') throw new InvalidDataException("PDF export failed");
            if (keepPdf != null) File.WriteAllBytes(keepPdf, pdf.ToArray());
            Console.WriteLine($"pdf_pages={pages} pdf_bytes={pdf.Length}");
            Console.WriteLine($"PASS works={repository.Works.Count} translation_pass={repository.TranslationPass} integrated={repository.IntegratedTranslationCount} searched={found.Done}");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL " + ex); return 1; }
        finally { ProfilePaths.CleanTestProfile(); }
    }
}

internal sealed class App : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new ReaderWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
