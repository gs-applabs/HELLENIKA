using System.IO;
using System.Diagnostics;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using System.Security.Cryptography;

namespace Hellenika.Desktop.Wpf.Services;

internal static class App15ManuscriptIndex
{
    internal sealed record PageEntry(int Page,string Text,bool Unreadable=false)
    {
        public string Caption=>$"Σελίδα {Page:N0} · "+(Unreadable?"Αδυναμία ανάγνωσης":string.IsNullOrWhiteSpace(Text)?"Χωρίς ενσωματωμένο κείμενο":Text.Length>100?Text[..100]+"…":Text);
    }
    internal sealed record Document(string Path,string Sha256,int PageCount);
    internal sealed record Result(PageEntry[] Entries,int Total,int Scanned,int Textless,int Failed);
    internal static Document Inspect(string path,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var stream=File.OpenRead(path);
        string sha=Convert.ToHexString(SHA256.HashData(stream));
        token.ThrowIfCancellationRequested();
        using var pdf=PdfDocument.Open(path);
        return new(path,sha,pdf.NumberOfPages);
    }
    private static FileStream OpenVerified(Document info)
    {
        var stream=File.OpenRead(info.Path);
        try
        {
            if(!Convert.ToHexString(SHA256.HashData(stream)).Equals(info.Sha256,StringComparison.Ordinal))
                throw new InvalidDataException("Ο τόμος έχει αλλάξει. Ανοίξτε ξανά το ευρετήριο.");
            stream.Position=0;return stream;
        }
        catch{stream.Dispose();throw;}
    }
    internal static Result Search(Document info,string query,IProgress<int>? progress,CancellationToken token)
    {
        var words=ReferenceTools.Normalize(query).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(words.Length==0)return new([],0,0,0,0);
        using var verified=OpenVerified(info);
        using var pdf=PdfDocument.Open(verified);
        if(pdf.NumberOfPages!=info.PageCount)throw new InvalidDataException("Ο τόμος άλλαξε. Ανοίξτε ξανά το ευρετήριο.");
        var entries=new List<PageEntry>();int total=0,textless=0,failed=0;
        for(int p=1;p<=pdf.NumberOfPages;p++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                string text=ContentOrderTextExtractor.GetText(pdf.GetPage(p));
                if(string.IsNullOrWhiteSpace(text))textless++;
                else if(words.All(word=>ReferenceTools.Normalize(text).Contains(word,StringComparison.Ordinal)))
                {
                    total++;
                    if(entries.Count<300)
                    {
                        text=string.Join(" ",text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
                        entries.Add(new(p,text.Length>800?text[..800]+"…":text));
                    }
                }
            }
            catch(Exception ex) when(ex is not OperationCanceledException and not OutOfMemoryException){failed++;}
            if(p%10==0||p==pdf.NumberOfPages)progress?.Report(p);
        }
        return new(entries.ToArray(),total,pdf.NumberOfPages,textless,failed);
    }
    internal static PageEntry ReadPage(Document info,int page)
    {
        if(page<1||page>info.PageCount)throw new ArgumentOutOfRangeException(nameof(page));
        using var verified=OpenVerified(info);
        using var pdf=PdfDocument.Open(verified);
        if(pdf.NumberOfPages!=info.PageCount)throw new InvalidDataException("Ο τόμος άλλαξε.");
        string text=ContentOrderTextExtractor.GetText(pdf.GetPage(page));
        return new(page,text.Length>100000?text[..100000]+"…":text);
    }
    // Use a known installed local browser for the original PDF's #page fragment.
    // If unavailable, open the original document in the registered PDF application.
    internal static bool OpenPage(Document info,int page)
    {
        if(page<1||page>info.PageCount)throw new ArgumentOutOfRangeException(nameof(page));
        using var verified=OpenVerified(info);
        foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)})
        {
            if(string.IsNullOrWhiteSpace(root))continue;
            string edge=Path.Combine(root,"Microsoft","Edge","Application","msedge.exe");
            if(!File.Exists(edge))continue;
            var start=new ProcessStartInfo(edge){UseShellExecute=false};
            start.ArgumentList.Add(new Uri(info.Path).AbsoluteUri+"#page="+page.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Process.Start(start);return true;
        }
        Process.Start(new ProcessStartInfo(info.Path){UseShellExecute=true});return false;
    }
}
