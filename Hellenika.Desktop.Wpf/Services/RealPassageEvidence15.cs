using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.ViewModels;

namespace Hellenika.Desktop.Wpf.Services;

// Internal real-data acceptance only. Exported passages exist solely in the
// disposable smoke profile. The receipt contains counts, not text or files.
internal static class RealPassageEvidence15
{
    internal static void Run(string output)
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        using var repo=new LibraryRepository(OverlayResources.OpenLibrary());
        if(repo.Works.Any(w=>w.Id.StartsWith("ci-",StringComparison.Ordinal)))
            throw new InvalidDataException("Actual corpus required");
        var byId=repo.Works.GroupBy(w=>w.Id,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.Ordinal);
        var assembly=typeof(TranslationDeltaOverlay).Assembly;
        var model=new MainViewModel(repo);
        int recovered=0,titles=0,formats=0,scopedRecords=0,unscopedRecords=0,matchedRefs=0;
        var unresolved=new List<object>();
        foreach(string workId in SourceBibliography.ReferencedWorkIds)
        {
            var rows=SourceBibliography.ReferencesFor(workId);
            if(!byId.TryGetValue(workId,out var w))
            {
                unresolved.Add(new{workId,reason="unknown work",records=rows.Count});continue;
            }
            var refs=repo.ReadBook(w).Sections.GroupBy(s=>s.Ref,StringComparer.Ordinal)
                .ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
            foreach(var row in rows)
            {
                if(row.Refs.Length==0){unscopedRecords++;continue;}
                scopedRecords++;
                foreach(string reference in row.Refs)
                {
                    if(refs.GetValueOrDefault(reference)==1)matchedRefs++;
                    else unresolved.Add(new{workId,reference,reason="missing or ambiguous reference"});
                }
            }
        }
        using(var stream=assembly.GetManifestResourceStream("Hellenika.Translations.index.json")!)
        using(var doc=JsonDocument.Parse(stream))
        {
            if(doc.RootElement.TryGetProperty("work_title_corrections",out var corrections))
            foreach(var entry in corrections.EnumerateArray())
            {
                string id=entry.GetProperty("work_id").GetString()!;
                var work=byId[id];
                if(work.Title!=entry.GetProperty("revised_title").GetString()||
                    work.EnglishTitle!=entry.GetProperty("revised_english_title").GetString())
                    throw new InvalidDataException("Corrected title not in runtime catalogue");
                model.SelectedWork=work;
                if(model.SelectedTitle!=work.Title)throw new InvalidDataException("Corrected title not in reader");
                titles++;
            }
        }
        var folder=Path.Combine(ProfilePaths.Root,"internal-edition-evidence");
        Directory.CreateDirectory(folder);
        try
        {
            foreach(string name in assembly.GetManifestResourceNames().Where(n=>n.StartsWith("Hellenika.Translations.SourceRecovery.",StringComparison.Ordinal)))
            {
                using var stream=assembly.GetManifestResourceStream(name)!;
                using var doc=JsonDocument.Parse(stream);
                foreach(var entry in doc.RootElement.GetProperty("entries").EnumerateArray())
                {
                    string id=entry.GetProperty("work_id").GetString()!,reference=entry.GetProperty("ref").GetString()!;
                    var work=byId[id];var book=repo.ReadBook(work);
                    var section=book.Sections.Single(s=>s.Ref==reference);
                    string original=entry.GetProperty("original_grc").GetString()!,restored=entry.GetProperty("restored_grc").GetString()!;
                    string url=entry.GetProperty("source_url").GetString()!;
                    if(section.Ancient!=restored||!section.HasRecoveredSource||!section.ModernDraft||!section.EnglishDraft||
                        !section.SourceRecoveryNote.Contains(original,StringComparison.Ordinal)||!section.SourceRecoveryNote.Contains(url,StringComparison.Ordinal))
                        throw new InvalidDataException("Runtime recovery text, draft flags or original provenance mismatch");
                    model.SelectedWork=work;
                    model.SetTripleCommand.Execute(null);
                    if(!model.TryNavigateReference(id,reference)||model.CurrentSection?.Ref!=reference||
                        model.LeftText!=restored||!model.LeftHeader.Contains("ΠΡΟΧΕΙΡΗ",StringComparison.Ordinal)||
                        !model.SectionExplanation.Contains(original,StringComparison.Ordinal))
                        throw new InvalidDataException("Recovered passage reader state mismatch");
                    var selection=new BookDetail{Sections=[section],Sources=book.Sources,EditorialNote=book.EditorialNote,
                        BackcoverParagraphs=book.BackcoverParagraphs};
                    const string mode="Παράλληλα · Νέα ελληνικά";
                    var plan=A5BookPrintService.Build(work,selection,mode);
                    string bodies=string.Join("\n",plan.Pages.Select(p=>p.Child.Tag).OfType<A5BookPrintService.LeafInfo>().Select(p=>p.Body));
                    if(!bodies.Contains("Αποκατεστημένη ανάγνωση",StringComparison.Ordinal)||
                        !bodies.Contains("Original reading",StringComparison.Ordinal))
                        throw new InvalidDataException("A5 recovery warning missing");
                    foreach(string ext in new[]{"txt","html","docx","epub","pdf"})
                    {
                        string path=Path.Combine(folder,"passage."+ext);
                        ReadingExportService.Save(work,selection,mode,path);
                        if(new FileInfo(path).Length==0)throw new InvalidDataException("Empty real passage export");
                        if(ext=="pdf")
                        {
                            using var pdf=File.OpenRead(path);
                            byte[] header=new byte[5];pdf.ReadExactly(header);
                            if(!header.AsSpan().SequenceEqual("%PDF-"u8))throw new InvalidDataException("Missing PDF header");
                        }
                        else
                        {
                            string content;
                            if(ext is "docx" or "epub")
                            {
                                using var archive=ZipFile.OpenRead(path);
                                using var member=archive.GetEntry(ext=="docx"?"word/document.xml":"OEBPS/book.xhtml")!.Open();
                                content=XDocument.Load(member).Root!.Value;
                            }
                            else
                            {
                                content=File.ReadAllText(path);
                                if(ext=="html")content=System.Net.WebUtility.HtmlDecode(content);
                            }
                            if(!content.Contains("Αποκατεστημένη ανάγνωση",StringComparison.Ordinal)||
                                !content.Contains("Original reading",StringComparison.Ordinal))
                                throw new InvalidDataException("Recovery warning absent from exported "+ext);
                        }
                        File.Delete(path);
                        formats++;
                    }
                    recovered++;
                }
            }
        }
        finally{Directory.Delete(folder,true);}
        if(recovered==0)throw new InvalidDataException("No real recovery records exercised");
        File.WriteAllText(output,JsonSerializer.Serialize(new{scope="REAL CORPUS INTERNAL PASSAGE QA - NOT DISTRIBUTION",
            pass=repo.TranslationPass,recovered,titles,formats,bibliographyWorks=SourceBibliography.WorkCount,
            bibliographyRecords=SourceBibliography.ReferenceCount,scopedRecords,unscopedRecords,matchedRefs,
            unresolvedCount=unresolved.Count,unresolved},new JsonSerializerOptions{WriteIndented=true}));
    }
}
