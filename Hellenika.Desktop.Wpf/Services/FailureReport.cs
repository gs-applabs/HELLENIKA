using System.IO;
namespace Hellenika.Desktop.Wpf.Services;

/// <summary>What the reader is told, and what is kept in the local log, when something fails.</summary>
public static class FailureReport
{
    public static string LogPath=>Path.Combine(ProfilePaths.Root,"errors.log");
    /// <summary>Appends the technical details to the local log. Returns false if even that was not possible.</summary>
    public static bool Log(string stage,Exception error,string? path=null)
    {
        try
        {
            path??=LogPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Keep one earlier file; the log never grows without limit.
            if(File.Exists(path)&&new FileInfo(path).Length>512*1024)File.Move(path,path+".old",true);
            File.AppendAllText(path,$"{DateTime.Now:yyyy-MM-dd HH:mm:ss} · {stage}{Environment.NewLine}{error}{Environment.NewLine}{Environment.NewLine}");
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }
    public static string Message(bool starting,Exception error,bool logged)
    {
        string what=starting
            ?error is InvalidDataException or FileNotFoundException or DirectoryNotFoundException
                ?"Η εφαρμογή δεν ξεκίνησε: τα δεδομένα της βιβλιοθήκης λείπουν ή είναι κατεστραμμένα. Εγκαταστήστε ξανά την εφαρμογή. Οι σημειώσεις σας δεν επηρεάζονται."
                :"Η εφαρμογή δεν μπόρεσε να ξεκινήσει."
            :"Παρουσιάστηκε απρόβλεπτο σφάλμα και η εφαρμογή θα κλείσει.";
        return what+"\n\n"+error.Message+(logged?"\n\nΛεπτομέρειες στο αρχείο:\n"+LogPath:"");
    }
}
