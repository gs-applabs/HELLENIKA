using System.Globalization;
using System.Text;
namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Stable polytonic Greek sorting: breathings and tonos do not alter A–Ω grouping.</summary>
public static class GreekAlphabet
{
    public const string Letters = "ΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ";
    public static string Key(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed=value.Trim().ToUpper(new CultureInfo("el-GR")).Normalize(NormalizationForm.FormD);
        var buffer=new StringBuilder(decomposed.Length);
        foreach(var c in decomposed)
        {
            var category=CharUnicodeInfo.GetUnicodeCategory(c);
            if(category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark) continue;
            buffer.Append(c=='Ϲ'?'Σ':c);
        }
        return buffer.ToString().Normalize(NormalizationForm.FormC);
    }
    public static bool StartsWith(string? text,string? letter) =>
        string.IsNullOrEmpty(letter)||Key(text).StartsWith(letter,StringComparison.Ordinal);
    public static IComparer<string> Comparer {get;}=Comparer<string>.Create((a,b)=>
        string.Compare(Key(a),Key(b),StringComparison.Ordinal));
}