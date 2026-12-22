using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

internal static class CorpusSearchEvidence15
{
    internal static void Run(string output)
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        using var repo=new LibraryRepository(OverlayResources.OpenLibrary());
        bool fixture=repo.Works.All(w=>w.Id.StartsWith("ci-",StringComparison.Ordinal));
        var sample=repo.Works.Where(repo.HasInstalledEdition).Take(128).ToArray();
        if(sample.Length!=128)throw new InvalidDataException("Incomplete search sample");
        var ids=sample.Select(w=>w.Id).ToHashSet(StringComparer.Ordinal);
        string greekQuery=fixture?"δοκιμή":"λόγος";
        var snapshots=sample.Select(w=>(Work:w,Sections:repo.ReadBook(w).Sections)).ToArray();
        var rows=new List<object>();
        foreach(bool word in new[]{false,true})
        foreach(string language in new[]{"Όλες οι γλώσσες","Αρχαίο","Νέα ελληνικά","English"})
        {
            // An English-only case must exercise actual English matches, not
            // merely demonstrate that Greek words are absent from English.
            string query=language=="English"?(fixture?"test":"the"):greekQuery;
            bool Included(string lang)=>language=="Όλες οι γλώσσες"||language==lang;
            var expected=new HashSet<(string,string)>();
            foreach(var item in snapshots)
            foreach(var section in item.Sections)
            {
                bool found=false;
                foreach(var (lang,body) in new[]{("Αρχαίο",section.Ancient),("Νέα ελληνικά",section.Modern),("English",section.English)})
                {
                    if(!Included(lang))continue;
                    int len;
                    int at=word?App15WordIndex.Find(body,query,out len):TextSearch.Find(body,query,0,out len);
                    if(at>=0&&len>0){found=true;break;}
                }
                if(found)expected.Add((item.Work.Id,section.Ref));
            }
            if(language=="English"&&expected.Count==0)
                throw new InvalidDataException("English sample has no positive matches");
            var timer=Stopwatch.StartNew();
            var first=CorpusScanner15.Scan(repo,ProfilePaths.SearchIndex,query,word,w=>ids.Contains(w.Id),Included,CancellationToken.None);
            long firstMs=timer.ElapsedMilliseconds;timer.Restart();
            var repeat=CorpusScanner15.Scan(repo,ProfilePaths.SearchIndex,query,word,w=>ids.Contains(w.Id),Included,CancellationToken.None);
            long repeatMs=timer.ElapsedMilliseconds;
            if(first.Failed!=0||repeat.Failed!=0||first.Done!=sample.Length||repeat.Done!=sample.Length||
                first.Matches!=expected.Count||repeat.Matches!=expected.Count||!first.Hits.SequenceEqual(repeat.Hits)||
                first.Hits.Length!=Math.Min(300,expected.Count)||
                first.Hits.Any(h=>!expected.Contains((h.WorkId,h.SectionRef)))||
                first.Hits.Select(h=>(h.WorkId,h.SectionRef)).Distinct().Count()!=first.Hits.Length)
                throw new InvalidDataException("Search scope/ranking mismatch: "+word+"/"+language);
            rows.Add(new{word,language,expected=expected.Count,returned=first.Hits.Length,firstMs,repeatMs,cacheHits=repeat.Cached});
        }
        using var canceled=new CancellationTokenSource();canceled.Cancel();
        bool observed=false;
        try{CorpusScanner15.Scan(repo,ProfilePaths.SearchIndex,greekQuery,false,w=>ids.Contains(w.Id),_=>true,canceled.Token);}
        catch(OperationCanceledException){observed=true;}
        if(!observed)throw new InvalidDataException("Search ignored cancellation");
        File.WriteAllText(output,JsonSerializer.Serialize(new{scope=fixture?"SYNTHETIC CI FIXTURE":"REAL CORPUS BOUNDED SAMPLE",
            works=sample.Length,sections=snapshots.Sum(x=>x.Sections.Count),checks=rows.Count,cancellation=observed,rows},new JsonSerializerOptions{WriteIndented=true}));
    }
}
