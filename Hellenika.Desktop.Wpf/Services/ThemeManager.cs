using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
namespace Hellenika.Desktop.Wpf.Services;
public enum ThemeMode { Dark=0, Light=1, Parchment=2 }
public static class ThemeManager
{
    private static readonly string PreferencesPath=Path.Combine(ProfilePaths.Root,"settings.json");
    public static ThemeMode Current {get;private set;}=ThemeMode.Parchment;
    public static string Label=>Current switch{ThemeMode.Dark=>"☾  Σκοτεινό",ThemeMode.Light=>"☼  Φωτεινό",_=>"▤  Σεπίια"};
    public static ThemeMode Load()
    {
        try {if(File.Exists(PreferencesPath))
        {
            using var json=JsonDocument.Parse(File.ReadAllText(PreferencesPath));
            int mode=json.RootElement.GetProperty("theme").GetInt32();return Enum.IsDefined(typeof(ThemeMode),mode)?(ThemeMode)mode:ThemeMode.Parchment;
        }}catch{ /* Corrupt preferences should not prevent reading offline books. */ }
        return ThemeMode.Parchment;
    }
    public static void Cycle()=>Apply((ThemeMode)(((int)Current+1)%3));
    public static void Apply(ThemeMode mode)
    {
        Current=mode;
        var p=mode switch
        {
            ThemeMode.Light=>new[]{"#F5F2EB","#FFFFFF","#E9E4D9","#FFFFFF","#263A40","#263A40","#625B50","#806239","#CFC3A8"},
            ThemeMode.Parchment=>new[]{"#F5F2EB","#E9E4D9","#FFFFFF","#F2E8D1","#514330","#263A40","#625B50","#806239","#CFC3A8"},
            _=>new[]{"#202327","#292E32","#343A3E","#202327","#D6D7D8","#E9E4D9","#B8B9B8","#C6AD81","#51565A"}
        };
        string[] keys=["ShellBrush","PanelBrush","PanelAltBrush","ReaderBrush","ReaderTextBrush","ForegroundBrush","MutedBrush","AccentBrush","StrokeBrush"];
        for(int i=0;i<keys.Length;i++) Application.Current.Resources[keys[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(p[i]));
        string[] opsisKeys=["OpsisBackgroundBrush","OpsisSurfaceBrush","OpsisBorderBrush","OpsisTextBrush","OpsisTextMutedBrush","OpsisAccentBrush"];
        int[] map=[0,1,8,5,6,7];
        for(int i=0;i<opsisKeys.Length;i++) Application.Current.Resources[opsisKeys[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(p[map[i]]));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);
            var temp=PreferencesPath+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {File.WriteAllText(temp,JsonSerializer.Serialize(new {theme=(int)Current}));File.Move(temp,PreferencesPath,true);}
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
        catch { /* Read-only profile: keep the current session's theme. */ }
    }
}