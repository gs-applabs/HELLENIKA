using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

public sealed record ReadingHighlight(string Id,string WorkId,string SectionRef,string Language,int Start,int Length,string Quote,string Color,string Fingerprint)
{
    public string Caption=>$"{Language} · {Quote}";
}
public sealed record ParagraphComparison(bool CanPair,IReadOnlyList<string> Modern,IReadOnlyList<string> English)
{
    public static ParagraphComparison Create(ReadingSection section)
    {
        var el=Split(section.Modern);
        var en=Split(section.English);
        // Matching counts alone are not evidence. Only draft translations explicitly
        // derived from the Modern Greek section are candidates for ordinal comparison.
        return new(section.EnglishSource=="modern_greek"&&el.Length>0&&el.Length==en.Length,el,en);
    }
    private static string[] Split(string text)=>Regex.Split(text.Trim(),@"\r?\n[ \t]*\r?\n(?:[ \t]*\r?\n)*")
        .Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray();
}
public static class AnnotationText
{
    public static string Fingerprint(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    public static bool Valid(ReadingHighlight mark,string text)
    {
        if(mark.Start<0||mark.Length<=0||mark.Start>text.Length||mark.Length>text.Length-mark.Start)return false;
        return string.Equals(mark.Fingerprint,Fingerprint(text),StringComparison.Ordinal)
            &&string.Equals(text.Substring(mark.Start,mark.Length),mark.Quote,StringComparison.Ordinal);
    }
}
