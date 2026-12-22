using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

// Test-only exports from a tiny synthetic edition. Actual curated bibliography
// is reused; the fixture is not a historical edition or a production book.
internal static class EditionEvidence15
{
    internal static void Run()
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        string folder=Environment.GetEnvironmentVariable("HELLENIKA_EDITION_EVIDENCE_DIR")
            ??throw new InvalidOperationException("Edition evidence directory required");
        if(Directory.Exists(folder)&&Directory.EnumerateFileSystemEntries(folder).Any())
            throw new InvalidOperationException("Edition evidence directory must be empty");
        Directory.CreateDirectory(folder);
        var work=new WorkRecord{Id="daw-ah",Title="ΣΥΝΘΕΤΙΚΗ ΔΟΚΙΜΗ — NOT PRODUCTION",AuthorName="CI FIXTURE",
            AuthorId="ci",Genre="Δοκιμή",Bundle="ci"};
        var detail=new BookDetail{Sections=[
            new ReadingSection{Ref="26",Label="26",Ancient="Ἀρχαῖος λόγος· ἀρετὴ καὶ σοφία.",
                Modern="Συνθετικό δοκιμαστικό κείμενο.",ModernDraft=true},
            new ReadingSection{Ref="27",Label="27",Ancient="Χωρίον ἄνευ μεταφράσεως."}
        ],Sources=[new SourceCredit("grc","Δοκιμαστική ενεργή πηγή","SYNTHETIC CI SOURCE","TestLicence",
            "https://example.org/fixture","","")]};
        const string mode="Παράλληλα · Νέα ελληνικά";
        var plan=A5BookPrintService.Build(work,detail,mode);
        int[] bibliography=plan.Pages.Select((p,i)=>(p,i)).Where(x=>x.p.Child.Tag is A5BookPrintService.LeafInfo leaf&&
            leaf.Label==SourceBibliography.EditionAppendixHeading).Select(x=>x.i+1).ToArray();
        if(bibliography.Length==0)throw new InvalidDataException("Bibliography absent from real A5 plan");
        var files=new List<object>();
        foreach(string extension in new[]{"pdf","docx","epub","html","txt"})
        {
            string name="synthetic-edition."+extension,path=Path.Combine(folder,name);
            ReadingExportService.Save(work,detail,mode,path);
            using var input=File.OpenRead(path);
            files.Add(new{name,bytes=input.Length,sha256=Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant()});
        }
        File.WriteAllText(Path.Combine(folder,"edition-evidence.json"),JsonSerializer.Serialize(new{
            scope="SYNTHETIC CI FIXTURE — NOT PRODUCTION",
            work=work.Id,exportedRefs=new[]{"26"},excludedRefs=new[]{"27"},
            pageCount=plan.Pages.Count,bibliographyPages=bibliography,
            blankPages=plan.Pages.Select((p,i)=>(p,i)).Where(x=>Equals(x.p.Child.Tag,"blank")).Select(x=>x.i+1).ToArray(),files
        },new JsonSerializerOptions{WriteIndented=true}));
    }
}
