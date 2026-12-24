using System.Globalization;
using System.Text;
using SkiaSharp;

namespace Hellenika.Linux;

/// <summary>Paper and margins in PDF points.</summary>
internal sealed record PageLayout(float Width, float Height, float Margin)
{
    internal static readonly PageLayout A5 = Create("A5", false, 17);
    internal static PageLayout Create(string paper, bool landscape, float marginMm)
    {
        (float w, float h) = paper == "A4" ? (595.28f, 841.89f) : (419.53f, 595.28f);
        float margin = Math.Clamp(marginMm, 8, 35) * 72f / 25.4f;
        return landscape ? new(h, w, margin) : new(w, h, margin);
    }
}

/// <summary>Pages of the open work, for PDF export and for CUPS printing.
/// The text is composed (NFC) so that polytonic letters are single glyphs.</summary>
internal static class PdfBook
{
    private const float Body = 10.5f, Leading = 15f;

    /// <summary>Writes the title page lines, a table of contents for the blocks
    /// that have a heading, and the blocks.</summary>
    /// <returns>The number of pages written.</returns>
    internal static int Write(Stream output, string author, string title, string subtitle,
        IReadOnlyList<(string Heading, string Text)> blocks, PageLayout? layout = null, CancellationToken token = default)
    {
        layout ??= PageLayout.A5;
        // The first pass finds the page of every heading; the contents have the
        // same number of lines in both passes, so the numbers stay valid.
        var found = new int[blocks.Count];
        Render(Stream.Null, author, title, subtitle, blocks, layout, null, found, token);
        return Render(output, author, title, subtitle, blocks, layout, found, new int[blocks.Count], token);
    }

    private static int Render(Stream output, string author, string title, string subtitle,
        IReadOnlyList<(string Heading, string Text)> blocks, PageLayout layout, int[]? numbers, int[] found, CancellationToken token)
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
        float y = 0, width = layout.Width - 2 * layout.Margin;

        void EndPage()
        {
            if (canvas == null) return;
            canvas.DrawText(pages.ToString(CultureInfo.InvariantCulture), layout.Width / 2, layout.Height - layout.Margin / 2,
                SKTextAlign.Center, text, paint);
            document.EndPage();
            canvas = null;
        }
        void Line(string line, SKFont font, float leading, string right = "")
        {
            token.ThrowIfCancellationRequested();
            if (canvas == null || y + leading > layout.Height - layout.Margin)
            {
                EndPage();
                canvas = document.BeginPage(layout.Width, layout.Height);
                pages++;
                y = layout.Margin;
            }
            y += leading;
            if (line.Length > 0) canvas.DrawText(line, layout.Margin, y, SKTextAlign.Left, font, paint);
            if (right.Length > 0) canvas.DrawText(right, layout.Width - layout.Margin, y, SKTextAlign.Right, font, paint);
        }
        void Paragraphs(string value, SKFont font, float leading)
        {
            foreach (var paragraph in Clean(value).Split('\n'))
                foreach (var line in Wrap(paragraph, font, width)) Line(line, font, leading);
        }

        Paragraphs(author, text, Leading);
        Paragraphs(title, large, 22);
        if (subtitle.Length > 0) Paragraphs(subtitle, text, Leading);
        if (blocks.Any(b => b.Heading.Length > 0))
        {
            Line("", text, Leading);
            Line("ΠΕΡΙΕΧΟΜΕΝΑ", heading, Leading);
            for (int i = 0; i < blocks.Count; i++)
            {
                if (blocks[i].Heading.Length == 0) continue;
                // One line per entry, so the number of contents pages is fixed.
                var label = Clean(blocks[i].Heading).Replace('\n', ' ');
                if (text.MeasureText(label) > width - 40)
                    label = label[..Math.Max(1, (int)text.BreakText(label, width - 50))] + "…";
                Line(label, text, Leading, numbers?[i].ToString(CultureInfo.InvariantCulture) ?? "");
            }
        }
        EndPage();
        for (int i = 0; i < blocks.Count; i++)
        {
            var (head, value) = blocks[i];
            if (head.Length > 0)
            {
                // Keep a heading with at least two lines of its text.
                if (canvas != null && y + 4 * Leading > layout.Height - layout.Margin) EndPage();
                Paragraphs(head, heading, Leading);
                found[i] = pages;
            }
            Paragraphs(value, text, Leading);
            Line("", text, Leading / 2);
        }
        EndPage();
        document.Close();
        return pages;
    }

    private static string Clean(string value) => value.Normalize(NormalizationForm.FormC).Replace("\r", "").Replace('\t', ' ');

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

    // Unhinted advances: screen hinting spaces the letters unevenly on paper.
    private static SKFont Font(SKTypeface face, float size) =>
        new(face, size) { Subpixel = true, LinearMetrics = true, Hinting = SKFontHinting.None };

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
