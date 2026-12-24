using System.IO.Compression;
using System.Xml.Linq;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Linux;

internal static partial class Program
{
    // Writes every export format from a real work and checks that each one opens.
    private static void SmokeExports(LibraryRepository repository, string? keepPdf)
    {
        var work = repository.Works.First(w => w.GreekTranslated > 2 && w.GreekTotal is > 4 and < 40 && repository.HasInstalledEdition(w));
        var book = repository.ReadBook(work);
        var folder = Directory.CreateTempSubdirectory("hellenika-smoke-export-").FullName;
        try
        {
            foreach (var mode in new[] { "Αρχαίο", "Νέα ελληνικά", "Παράλληλα" })
                foreach (var extension in new[] { "txt", "html", "epub", "docx", "pdf" })
                {
                    var path = Path.Combine(folder, "book." + extension);
                    ReadingExportService.Save(work, book, mode, path);
                    if (new FileInfo(path).Length < 500) throw new InvalidDataException("Empty export: " + extension);
                    if (extension is "epub" or "docx")
                    {
                        using var zip = ZipFile.OpenRead(path);
                        foreach (var entry in zip.Entries.Where(e => e.Name.EndsWith(".xml") || e.Name.EndsWith(".xhtml") || e.Name.EndsWith(".opf") || e.Name.EndsWith(".rels")))
                        {
                            using var stream = entry.Open();
                            XDocument.Load(stream);
                        }
                    }
                }
            using var a4 = new MemoryStream();
            int pages = ReadingExportService.WritePdf(a4, work, book, "Παράλληλα", PageLayout.Create("A4", true, 12));
            if (pages < 2 || a4.GetBuffer()[0] != (byte)'%') throw new InvalidDataException("PDF export failed");
            if (keepPdf != null) File.Copy(Path.Combine(folder, "book.pdf"), keepPdf, true);
            Console.WriteLine($"exports=OK work={work.Id} a4_landscape_pages={pages}");
        }
        finally { Directory.Delete(folder, true); }
    }
}
