using System.Globalization;
using System.Text;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Book-display uppercase without Greek accents/breathings.
/// Running prose and ancient source text retain their original diacritics.</summary>
public static class GreekTypography
{
    public static string UpperTitle(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var normalized = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                continue;
            builder.Append(ch);
        }
        return builder.ToString().ToUpper(CultureInfo.GetCultureInfo("el-GR"))
            .Normalize(NormalizationForm.FormC);
    }
}