using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Linux;

namespace Hellenika.Desktop.Wpf.Services;

// The Linux side of the shared export service. TXT, HTML and EPUB are written by
// the Windows code; PDF and DOCX need a page engine, so they are composed here
// from the same selected sections, notes, sources and summary.
public static partial class ReadingExportService
{
    internal static IReadOnlyList<(string Heading, string Text)> Blocks(WorkRecord work, BookDetail detail, string mode)
    {
        var sections = Entries(detail, mode);
        var blocks = new List<(string, string)>();
        if (!string.IsNullOrWhiteSpace(detail.EditorialNote)) blocks.Add(("ΕΚΔΟΤΙΚΗ ΕΙΣΑΓΩΓΗ", detail.EditorialNote));
        foreach (var (index, section, body) in sections)
            blocks.Add(($"{index + 1}. {ChapterLabel(section, index)}",
                string.IsNullOrWhiteSpace(section.EditionExplanation) ? body
                    : body + "\n\nΣΗΜΕΙΩΣΕΙΣ · ΕΠΕΞΗΓΗΣΕΙΣ\n" + section.EditionExplanation));
        if (detail.SourcesFor(mode).Count > 0) blocks.Add((BookDetail.SourcesHeading, detail.SourcesText(mode)));
        var bibliography = SourceBibliography.EditionAppendix(work.Id, sections.Select(row => row.section));
        if (bibliography.Length > 0) blocks.Add((SourceBibliography.EditionAppendixHeading, string.Join("\n\n", bibliography)));
        blocks.Add(("ΟΠΙΣΘΟΦΥΛΛΟ", BackcoverDescription(detail)));
        return blocks;
    }

    private static string Subtitle(BookDetail detail, string mode) =>
        $"{mode}\nΔιαθέσιμες ενότητες: {Entries(detail, mode).Count}/{detail.Sections.Count}";

    internal static int WritePdf(Stream output, WorkRecord work, BookDetail detail, string mode, PageLayout? layout = null)
    {
        RequireSupportedMode(mode);
        if (Entries(detail, mode).Count == 0)
            throw new InvalidOperationException("Δεν υπάρχουν διαθέσιμες πλήρεις ενότητες για τη συγκεκριμένη γλώσσα/αντιπαραβολή.");
        return PdfBook.Write(output, work.AuthorName, work.Title, Subtitle(detail, mode), Blocks(work, detail, mode), layout);
    }

    private static void SavePdf(WorkRecord work, BookDetail detail, string mode, string path)
    {
        using var stream = File.Create(path);
        WritePdf(stream, work, detail, mode);
    }

    private static void SaveDocx(WorkRecord work, BookDetail detail, string mode, string path, ReaderTypography type)
    {
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        XElement Paragraph(string value, string? style = null)
        {
            var run = new XElement(w + "r");
            var lines = new string(value.Replace("\r\n", "\n").Where(c => c is '\n' or '\t' || !char.IsControl(c)).ToArray()).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) run.Add(new XElement(w + "br"));
                run.Add(new XElement(w + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), lines[i]));
            }
            return new XElement(w + "p",
                style == null ? null : new XElement(w + "pPr", new XElement(w + "pStyle", new XAttribute(w + "val", style))), run);
        }
        XElement Style(string id, string name, int halfPoints, bool heading) =>
            new(w + "style", new XAttribute(w + "type", "paragraph"), new XAttribute(w + "styleId", id),
                heading ? null : new XAttribute(w + "default", "1"),
                new XElement(w + "name", new XAttribute(w + "val", name)),
                heading ? new XElement(w + "pPr", new XElement(w + "keepNext"), new XElement(w + "outlineLvl", new XAttribute(w + "val", 0))) : null,
                new XElement(w + "rPr", heading ? new XElement(w + "b") : null, new XElement(w + "sz", new XAttribute(w + "val", halfPoints))));

        var body = new XElement(w + "body",
            Paragraph(GreekTypography.UpperTitle(work.AuthorName)),
            Paragraph(GreekTypography.UpperTitle(work.Title), "Heading1"),
            Paragraph(Subtitle(detail, mode)));
        foreach (var (heading, value) in Blocks(work, detail, mode))
        {
            body.Add(Paragraph(heading, "Heading1"));
            body.Add(Paragraph(value));
        }
        // A5 with the same margins as the PDF.
        body.Add(new XElement(w + "sectPr",
            new XElement(w + "pgSz", new XAttribute(w + "w", 8391), new XAttribute(w + "h", 11906)),
            new XElement(w + "pgMar", new XAttribute(w + "top", 964), new XAttribute(w + "right", 964),
                new XAttribute(w + "bottom", 964), new XAttribute(w + "left", 964))));

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Entry(zip, "[Content_Types].xml", "<?xml version='1.0' encoding='UTF-8'?><Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/word/document.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml'/><Override PartName='/word/styles.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml'/></Types>");
        Entry(zip, "_rels/.rels", "<?xml version='1.0' encoding='UTF-8'?><Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument' Target='word/document.xml'/></Relationships>");
        Entry(zip, "word/_rels/document.xml.rels", "<?xml version='1.0' encoding='UTF-8'?><Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles' Target='styles.xml'/></Relationships>");
        Entry(zip, "word/styles.xml", new XElement(w + "styles", Style("Normal", "Normal", type.HalfPoints, false), Style("Heading1", "heading 1", 26, true)).ToString());
        Entry(zip, "word/document.xml", new XElement(w + "document", new XAttribute(XNamespace.Xmlns + "w", w.NamespaceName), body).ToString(SaveOptions.DisableFormatting));
    }
}
