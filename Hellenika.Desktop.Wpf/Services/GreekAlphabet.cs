using System.Globalization;
using System.Text;
namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Stable polytonic Greek sorting: breathings and tonos do not alter A–Ω grouping.</summary>
public static class GreekAlphabet
{
    public const string Letters = "ΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ";
    /// <summary>Capitals without accents, brackets or quotes: the form used to sort, group and search.</summary>
    public static string Key(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        // Accents come off before capitalising: letters such as ῆ have no single capital of their own.
        var decomposed=value.Trim().Normalize(NormalizationForm.FormD);
        var greek=CultureInfo.GetCultureInfo("el-GR");
        var buffer=new StringBuilder(decomposed.Length);
        foreach(var raw in decomposed)
        {
            var category=CharUnicodeInfo.GetUnicodeCategory(raw);
            if(category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark) continue;
            var c=char.ToUpper(raw,greek);
            if(char.IsLetterOrDigit(c)||char.IsSurrogate(c)) buffer.Append(c=='Ϲ'?'Σ':c);
            else if(char.IsWhiteSpace(c)||c=='-') buffer.Append(' ');
        }
        return buffer.ToString().Trim().Normalize(NormalizationForm.FormC);
    }
    /// <summary>Greek titles come first in A–Ω order; Latin-script titles follow them.</summary>
    public static string SortKey(string? value)
    {
        string key=Key(value);
        return (key.Length>0&&Letters.Contains(key[0])?"0":"1")+key;
    }
    /// <summary>The words of a search box entry; a record matches when it has every one of them.</summary>
    public static string[] Words(string? query)=>Key(query).Split(' ',StringSplitOptions.RemoveEmptyEntries);
    public static bool HasAll(string foldedText,string[] words)=>words.All(w=>foldedText.Contains(w,StringComparison.Ordinal));
    public static bool StartsWith(string? text,string? letter) =>
        string.IsNullOrEmpty(letter)||Key(text).StartsWith(letter,StringComparison.Ordinal);
    public static IComparer<string> Comparer {get;}=Comparer<string>.Create((a,b)=>
        string.Compare(SortKey(a),SortKey(b),StringComparison.Ordinal));
}