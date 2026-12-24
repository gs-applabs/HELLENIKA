using System.Globalization;
#if !HELLENIKA_LINUX
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
#endif
namespace Hellenika.Desktop.Wpf.Services;
public sealed record ReaderTypography(string Font,double Dip,int AlignmentIndex,bool Hyphenation)
{
    public static ReaderTypography Default {get;}=new("Georgia",10.6*96/72,0,false);
#if !HELLENIKA_LINUX
    public TextAlignment Alignment=>AlignmentIndex==2?TextAlignment.Justify:AlignmentIndex==1?TextAlignment.Right:TextAlignment.Left;
#endif
    public string WordAlignment=>AlignmentIndex==2?"both":AlignmentIndex==1?"right":"left";
    public int HalfPoints=>(int)Math.Round(Dip*72/96*2);
    public string Css=>"font-family:'"+string.Concat(Font.Select(c=>c<' '||"'\\<>&\"".Contains(c)?"\\"+((int)c).ToString("x",CultureInfo.InvariantCulture)+" ":c.ToString()))+"',serif;font-size:"+(Dip*72/96).ToString("0.##",CultureInfo.InvariantCulture)+"pt;text-align:"+(AlignmentIndex==2?"justify":WordAlignment)+";hyphens:"+(Hyphenation?"auto":"none");
#if !HELLENIKA_LINUX
    public static XmlLanguage Language(string code)=>XmlLanguage.GetLanguage(code=="el"?"el-GR":code=="en"?"en-US":"grc");
    // Check an actual regular glyph face, not WPF fallback fonts. Check all
    // assigned letters/marks in Greek Extended plus frequent combining marks.
    public static string[] PolytonicFonts()
    {
        var required=Enumerable.Range(0x1F00,0x100).Where(i=>CharUnicodeInfo.GetUnicodeCategory((char)i) is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.NonSpacingMark).Concat("αβγδεζηθικλμνξοπρστυφχψωΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩς\u0300\u0301\u0304\u0306\u0308\u0313\u0314\u0342\u0345".Select(c=>(int)c)).Distinct().ToArray();
        var result=new List<string>();
        foreach(var family in Fonts.SystemFontFamilies)
        {
            try
            {
                var face=new Typeface(family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
                if(face.TryGetGlyphTypeface(out var glyph)&&required.All(c=>glyph.CharacterToGlyphMap.TryGetValue(c,out var index)&&index!=0))result.Add(family.Source);
            }
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or System.IO.IOException or NotSupportedException){}
        }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
#endif
}
