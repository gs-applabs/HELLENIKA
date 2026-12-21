using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
namespace Hellenika.Desktop.Wpf.Services;
/// <summary>The stored numbers of the first three themes never change; the rest are the named Opsis.UI palettes.</summary>
public enum ThemeMode { Dark=0, Light=1, Parchment=2, Midnight=3, Forest=4, Dawn=5, Contrast=6, Marble=7, Aegean=8, Obsidian=9 }
/// <summary>The brushes of one theme. AccentFill is the palette accent; Accent is that colour made readable as text.</summary>
public sealed record ThemePalette(bool IsDark,Color Shell,Color Panel,Color PanelAlt,Color Reader,Color ReaderText,
    Color Foreground,Color Muted,Color Accent,Color Stroke,Color AccentFill,Color OnAccent,Color Hover,Color Selection);
public static class ThemeManager
{
    private static readonly string PreferencesPath=Path.Combine(ProfilePaths.Root,"settings.json");
    public static ThemeMode Current {get;private set;}=ThemeMode.Parchment;
    public static bool IsDark {get;private set;}
    public static int ReaderPaperMode {get;private set;}
    public static int ReaderFontChoice {get;private set;}
    public static int ReaderMarginChoice {get;private set;}=1;
    public static string? ReaderFontName {get;private set;}
    public static int ReaderAlignment {get;private set;}
    public static bool ReaderHyphenation {get;private set;}
    public static void SetReaderLayout(string font,int alignment,bool hyphenation)
    {
        if(ReaderFontName==font&&ReaderAlignment==alignment&&ReaderHyphenation==hyphenation)return;
        ReaderFontName=font;ReaderAlignment=Math.Clamp(alignment,0,2);ReaderHyphenation=hyphenation;SavePreferences();
    }
    public static void SetReaderTypography(int font,int margin)
    {
        font=Math.Clamp(font,0,5);margin=Math.Clamp(margin,0,2);
        if(ReaderFontChoice==font&&ReaderMarginChoice==margin)return;
        ReaderFontChoice=font;ReaderMarginChoice=margin;SavePreferences();
    }
    public static void SetReaderPaper(int mode){ReaderPaperMode=Math.Clamp(mode,0,3);Apply(Current);}
    public static void SetReducedMotion(bool reduced){Hellenika.Desktop.Wpf.Views.App15IconMotion.UserReduced=reduced;Apply(Current);}
    public static (Color Paper,Color Ink) ReaderColors(ThemeMode mode,int paper)
    {
        var palette=Palette(mode);
        if(mode==ThemeMode.Contrast||SystemParameters.HighContrast)return(Colors.Black,Colors.White);
        return paper switch{1=>(C("#FFFCF6"),C("#34322C")),2=>(C("#F2E8D1"),C("#514330")),3=>(C("#20262D"),C("#E8E3D8")),_=>(palette.Reader,palette.ReaderText)};
    }
    public static string NameOf(ThemeMode mode)=>mode switch
    {
        ThemeMode.Dark=>"Σκοτεινό",ThemeMode.Light=>"Φωτεινό",ThemeMode.Midnight=>"Μεσάνυχτα",ThemeMode.Forest=>"Δάσος",
        ThemeMode.Marble=>"Μάρμαρο",ThemeMode.Aegean=>"Αιγαίο",ThemeMode.Obsidian=>"Οψιδιανός",
        ThemeMode.Dawn=>"Αυγή",ThemeMode.Contrast=>"Υψηλή αντίθεση",_=>"Περγαμηνή"
    };
    public static string Label=>SystemParameters.HighContrast&&Current!=ThemeMode.Contrast
        ?NameOf(ThemeMode.Contrast)+" (Windows) ▾":NameOf(Current)+" ▾";
    public static ThemeMode Load()
    {
        try {if(File.Exists(PreferencesPath))
        {
            using var input=new FileStream(PreferencesPath,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(input.Length>64*1024)return ThemeMode.Parchment;
            var bytes=new byte[(int)input.Length];input.ReadExactly(bytes);
            if(input.ReadByte()!=-1)return ThemeMode.Parchment;
            using var json=JsonDocument.Parse(bytes);
            if(json.RootElement.TryGetProperty("readerPaper",out var paper)&&paper.TryGetInt32(out int p))ReaderPaperMode=Math.Clamp(p,0,3);
            if(json.RootElement.TryGetProperty("readerFontChoice",out var font)&&font.TryGetInt32(out int f))ReaderFontChoice=Math.Clamp(f,0,5);
            if(json.RootElement.TryGetProperty("readerMarginChoice",out var margin)&&margin.TryGetInt32(out int m))ReaderMarginChoice=Math.Clamp(m,0,2);
            if(json.RootElement.TryGetProperty("readerFontName",out var name)&&name.ValueKind==JsonValueKind.String&&name.GetString() is {Length:>0 and <=200} family)ReaderFontName=family;
            if(json.RootElement.TryGetProperty("readerAlignment",out var align)&&align.TryGetInt32(out int al))ReaderAlignment=Math.Clamp(al,0,2);
            if(json.RootElement.TryGetProperty("readerHyphenation",out var hyphen)&&hyphen.ValueKind is JsonValueKind.True or JsonValueKind.False)ReaderHyphenation=hyphen.GetBoolean();
            if(json.RootElement.TryGetProperty("reduceMotion",out var motion)&&motion.ValueKind is JsonValueKind.True or JsonValueKind.False)Hellenika.Desktop.Wpf.Views.App15IconMotion.UserReduced=motion.GetBoolean();
            int mode=json.RootElement.GetProperty("theme").GetInt32();return Enum.IsDefined(typeof(ThemeMode),mode)?(ThemeMode)mode:ThemeMode.Parchment;
        }}catch{ /* Corrupt preferences should not prevent reading offline books. */ }
        return ThemeMode.Parchment; // system contrast is transient, not the saved theme
    }
    public static ThemePalette Palette(ThemeMode mode)=>mode switch
    {
        // Opsis.UI 0.6.0 palettes: background, surface, border, text, muted text, accent.
        ThemeMode.Dark=>Opsis(true,"#18181C","#24242A","#3E3E48","#EBEBF0","#A0A0AC","#00BCD4"),
        ThemeMode.Light=>Opsis(false,"#F3F3F7","#FFFFFF","#D6D6DE","#1C1C20","#60606C","#00BCD4"),
        ThemeMode.Midnight=>Opsis(true,"#0B1020","#161F3A","#2D3A60","#E8EEFF","#7886AA","#6EA8FF"),
        ThemeMode.Forest=>Opsis(true,"#0D1410","#18261E","#30483A","#E8F5EC","#7A9484","#48D68C"),
        ThemeMode.Dawn=>Opsis(false,"#FBF6F0","#F5ECE2","#E0D0BE","#2C2018","#927C6A","#D66028"),
        ThemeMode.Contrast=>Opsis(true,"#000000","#0E0E0E","#FFFFFF","#FFFFFF","#C8C8C8","#FFDD00"),
        ThemeMode.Marble=>Build(false,C("#F5F3EF"),C("#E9E5DD"),C("#FFFFFF"),C("#FAF8F3"),C("#333B38"),C("#333B38"),C("#565D58"),C("#685025"),C("#C8C1B5")),
        ThemeMode.Aegean=>Build(false,C("#E7EFF3"),C("#DCE7ED"),C("#F7FBFD"),C("#F1F7FA"),C("#203D50"),C("#203D50"),C("#405D70"),C("#285B78"),C("#B5C9D4")),
        ThemeMode.Obsidian=>Build(true,C("#1C2421"),C("#28322E"),C("#303B35"),C("#202923"),C("#F2E9D8"),C("#F2E9D8"),C("#C0C9BB"),C("#D8BC7B"),C("#52665A")),
        // HELLENIKA's own parchment, the default.
        _=>Build(false,C("#F5F2EB"),C("#E9E4D9"),C("#FFFFFF"),C("#F2E8D1"),C("#514330"),C("#263A40"),C("#625B50"),C("#806239"),C("#CFC3A8"))
    };
    private static ThemePalette Opsis(bool dark,string background,string surface,string border,string text,string muted,string accent)
        =>Build(dark,C(background),C(surface),Blend(C(surface),C(text),0.04),C(background),C(text),C(text),C(muted),C(accent),C(border));
    private static ThemePalette Build(bool dark,Color shell,Color panel,Color alt,Color reader,Color readerText,Color text,Color muted,Color accent,Color stroke)
    {
        var selection=Blend(alt,accent,0.16);var hover=Blend(alt,text,0.08);
        Color[] under=[shell,panel,alt,reader,hover,selection];
        var onAccent=Contrast(accent,Colors.White)>=Contrast(accent,Colors.Black)?Colors.White:Colors.Black;
        return new(dark,shell,panel,alt,reader,readerText,text,Readable(muted,under,dark),Readable(accent,under,dark),stroke,accent,onAccent,hover,selection);
    }
    private static Color C(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    private static Color Blend(Color from,Color to,double amount)=>Color.FromRgb(
        (byte)Math.Round(from.R+(to.R-from.R)*amount),(byte)Math.Round(from.G+(to.G-from.G)*amount),(byte)Math.Round(from.B+(to.B-from.B)*amount));
    // Text accent is already contrast-adjusted against all shell surfaces.
    public static Color FocusOutline(ThemeMode mode)=>Palette(mode).Accent;
    public static double Contrast(Color a,Color b)
    {
        static double Channel(byte v){var s=v/255.0;return s<=0.04045?s/12.92:Math.Pow((s+0.055)/1.055,2.4);}
        static double Luminance(Color c)=>0.2126*Channel(c.R)+0.7152*Channel(c.G)+0.0722*Channel(c.B);
        double first=Luminance(a),second=Luminance(b);
        return (Math.Max(first,second)+0.05)/(Math.Min(first,second)+0.05);
    }
    // Moves a text colour towards white or black until it reads (4.5:1) on every surface it is used on.
    private static Color Readable(Color color,Color[] surfaces,bool dark)
    {
        for(int step=0;step<30&&surfaces.Any(s=>Contrast(color,s)<4.5);step++)color=Blend(color,dark?Colors.White:Colors.Black,0.08);
        return color;
    }
    public static void Apply(ThemeMode mode)
    {
        Current=mode;
        RefreshSystemAppearance();
        SavePreferences();
    }
    // Honour Windows contrast for the whole reader, without replacing the user's
    // preferred theme or writing profile data when the OS setting changes.
    public static void RefreshSystemAppearance()
    {
        var mode=SystemParameters.HighContrast?ThemeMode.Contrast:Current;
        var p=Palette(mode);IsDark=p.IsDark;
        void Set(string key,Color color)=>Application.Current.Resources[key]=new SolidColorBrush(color);
        var reader=ReaderColors(mode,ReaderPaperMode);
        Set("ShellBrush",p.Shell);Set("PanelBrush",p.Panel);Set("PanelAltBrush",p.PanelAlt);Set("ReaderBrush",reader.Paper);
        Set("ReaderTextBrush",reader.Ink);Set("ForegroundBrush",p.Foreground);Set("MutedBrush",p.Muted);Set("AccentBrush",p.Accent);
        Set("StrokeBrush",p.Stroke);Set("AccentFillBrush",p.AccentFill);Set("OnAccentBrush",p.OnAccent);Set("HoverBrush",p.Hover);Set("SelectionBrush",p.Selection);
        Set("FocusOutlineBrush",FocusOutline(mode));
        Set("OpsisBackgroundBrush",p.Shell);Set("OpsisSurfaceBrush",p.Panel);Set("OpsisBorderBrush",p.Stroke);
        Set("OpsisTextBrush",p.Foreground);Set("OpsisTextMutedBrush",p.Muted);Set("OpsisAccentBrush",p.AccentFill);
        // A find result stays marked while the keyboard is still in the search box.
        Application.Current.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=SystemParameters.HighContrast?SystemColors.HighlightBrush:new SolidColorBrush(p.AccentFill);
        Application.Current.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey]=SystemParameters.HighContrast?SystemColors.HighlightTextBrush:new SolidColorBrush(p.OnAccent);
    }
    private static void SavePreferences()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);
            var temp=PreferencesPath+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    JsonSerializer.Serialize(output,new {theme=(int)Current,readerPaper=ReaderPaperMode,readerFontChoice=ReaderFontChoice,readerMarginChoice=ReaderMarginChoice,readerFontName=ReaderFontName,readerAlignment=ReaderAlignment,readerHyphenation=ReaderHyphenation,reduceMotion=Hellenika.Desktop.Wpf.Views.App15IconMotion.UserReduced});
                    output.Flush(true);
                }
                File.Move(temp,PreferencesPath,true);
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
        catch { /* Read-only profile: keep the current session's theme. */ }
    }
    /// <summary>Matches the Windows title bar to the theme (ignored by Windows versions without the setting).</summary>
    public static void ApplyTitleBar(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;
        if(handle==IntPtr.Zero)return;
        int dark=IsDark?1:0;
        _=DwmSetWindowAttribute(handle,20,ref dark,sizeof(int));
    }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
}
