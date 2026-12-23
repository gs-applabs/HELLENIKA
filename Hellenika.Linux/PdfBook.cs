using System.Globalization;
using System.Text;
using SkiaSharp;

namespace Hellenika.Linux;

/// <summary>A5 pages of the open work, for PDF export and for CUPS printing.
/// The text is composed (NFC) so that polytonic letters are single glyphs.</summary>
internal static class PdfBook
{
    private const float Width = 419.53f, Height = 595.28f, Margin = 48f, Body = 10.5f, Leading = 15f;

    /// <returns>The number of pages written.</returns>
    internal static int Write(Stream output, string author, string title,
        IEnumerable<(string Heading, string Text)> blocks, CancellationToken token = default)
    {
        using var regular = Typeface(SKFontStyle.Normal);
        using var bold = Typeface(SKFontStyle.Bold);
        using var text = Font(regular, Body);
        using var heading = Font(bold, Body);
        using var large = Font(bold, 16);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var document = SKDocument.CreatePdf(output, new SKDocumentPdfMetadata
        {
            Title = title, Author = author, Creator = "HELLENIKA", Producer = "HELLENIKA"
        }) ?? throw new IOException("Δεν δημιουργήθηκε το PDF.");

        SKCanvas? canvas = null;
        int pages = 0;
        float y = 0;

        void EndPage()
        {
            if (canvas == null) return;
            canvas.DrawText(pages.ToString(CultureInfo.InvariantCulture), Width / 2, Height - 26, SKTextAlign.Center, text, paint);
            document.EndPage();
            canvas = null;
        }
        void Line(string line, SKFont font, float leading)
        {
            token.ThrowIfCancellationRequested();
            if (canvas == null || y + leading > Height - Margin)
            {
                EndPage();
                canvas = document.BeginPage(Width, Height);
                pages++;
                y = Margin;
            }
            y += leading;
            if (line.Length > 0) canvas.DrawText(line, Margin, y, SKTextAlign.Left, font, paint);
        }
        void Paragraphs(string value, SKFont font, float leading)
        {
            foreach (var paragraph in value.Normalize(NormalizationForm.FormC).Replace("\r", "").Split('\n'))
                foreach (var line in Wrap(paragraph, font, Width - 2 * Margin)) Line(line, font, leading);
        }

        Paragraphs(author, text, Leading);
        Paragraphs(title, large, 22);
        Line("", text, Leading);
        foreach (var (head, value) in blocks)
        {
            if (head.Length > 0) Paragraphs(head, heading, Leading);
            Paragraphs(value, text, Leading);
            Line("", text, Leading / 2);
        }
        EndPage();
        document.Close();
        return pages;
    }

    // Unhinted advances: screen hinting spaces the letters unevenly on paper.
    private static SKFont Font(SKTypeface face, float size) =>
        new(face, size) { Subpixel = true, LinearMetrics = true, Hinting = SKFontHinting.None };

    private static IEnumerable<string> Wrap(string paragraph, SKFont font, float width)
    {
        var line = "";
        foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (font.MeasureText(candidate) <= width) { line = candidate; continue; }
            if (line.Length > 0) yield return line;
            line = word;
            // A single token wider than the page (an address) is cut, never clipped.
            while (font.MeasureText(line) > width)
            {
                int length = Math.Max(1, (int)font.BreakText(line, width));
                if (char.IsHighSurrogate(line[length - 1])) length++;
                yield return line[..length];
                line = line[length..];
            }
        }
        yield return line;
    }

    private static SKTypeface Typeface(SKFontStyle style)
    {
        // Prefer a serif that really has the polytonic block.
        foreach (var family in new[] { "Noto Serif", "DejaVu Serif", "Liberation Serif" })
        {
            var face = SKTypeface.FromFamilyName(family, style);
            if (face != null && face.FamilyName == family && face.ContainsGlyphs("ᾷῷἄ")) return face;
            face?.Dispose();
        }
        return SKFontManager.Default.MatchCharacter(null, style, null, 'ᾷ')
            ?? throw new IOException("Δεν βρέθηκε γραμματοσειρά με πολυτονικό. Εγκαταστήστε fonts-dejavu-core.");
    }
}
