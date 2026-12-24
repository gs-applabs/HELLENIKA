using System.IO;
namespace Hellenika.Desktop.Wpf.Services;
/// <summary>Smoke tests must never overwrite the real user's reading profile.</summary>
internal static class ProfilePaths
{
    internal static readonly bool IsTest=Environment.GetCommandLineArgs().Any(a=>a.StartsWith("--smoke-",StringComparison.OrdinalIgnoreCase));
    public static string Root {get;}=IsTest?Path.Combine(Path.GetTempPath(),"Hellenika-Smoke-"+Guid.NewGuid().ToString("N")):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,Environment.SpecialFolderOption.DoNotVerify),"Hellenika-1.5-preview");
    internal static string SearchIndex=>IsTest?Path.Combine(Root,"SearchIndex"):
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify),"Hellenika-1.5-preview","SearchIndex");
    public static void CleanTestProfile()
    {
        if(IsTest)try{if(Directory.Exists(Root))Directory.Delete(Root,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
