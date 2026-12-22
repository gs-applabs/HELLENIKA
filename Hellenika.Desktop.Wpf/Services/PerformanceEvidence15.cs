using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

// Local bounded performance observation. Not a real-library certification when
// the executable contains the synthetic CI fixture. No personal data or queries
// are written to the user's cache or reader profile.
internal static class PerformanceEvidence15
{
    internal static void Run(string output)
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        using var process=Process.GetCurrentProcess();
        var clock=Stopwatch.StartNew();
        using var repository=new LibraryRepository(OverlayResources.OpenLibrary());
        long repositoryMs=clock.ElapsedMilliseconds;
        bool fixture=repository.Works.Any(w=>w.Id.StartsWith("ci-",StringComparison.Ordinal));
        var works=repository.Works.Where(repository.HasInstalledEdition).Take(128).ToArray();
        if(works.Length==0)throw new InvalidDataException("No installed editions");
        string query=fixture?"δοκιμή":"λόγος";
        var index=new App15DiskTextIndex(Path.Combine(ProfilePaths.Root,"performance-index"));
        var token=CancellationToken.None;
        var keys=new List<string>();
        var timer=Stopwatch.StartNew();
        foreach(var work in works)keys.Add(repository.SearchProjectionKey(work,token));
        long firstKeysMs=timer.ElapsedMilliseconds;
        timer.Restart();
        var repeatedKeys=works.Select(w=>repository.SearchProjectionKey(w,token)).ToArray();
        long repeatKeysMs=timer.ElapsedMilliseconds;
        if(!keys.SequenceEqual(repeatedKeys))throw new InvalidDataException("Projection key changed");
        int firstMatches=0,repeatMatches=0,cacheHits=0,sectionCount=0;
        static int Match(MainWindow.IndexedSection15[] sections,string query)=>
            sections.Count(s=>TextSearch.Find(s.Ancient,query,0,out _)>=0||
                TextSearch.Find(s.Modern,query,0,out _)>=0||TextSearch.Find(s.English,query,0,out _)>=0);
        timer.Restart();
        for(int i=0;i<works.Length;i++)
        {
            var rows=repository.ReadBook(works[i]).Sections.Select(s=>new MainWindow.IndexedSection15(s.Ref,s.Label,s.Ancient,s.Modern,s.English)).ToArray();
            sectionCount+=rows.Length;firstMatches+=Match(rows,query);
            index.Write(keys[i],rows);
        }
        long initialReadIndexSearchMs=timer.ElapsedMilliseconds;
        timer.Restart();
        for(int i=0;i<works.Length;i++)
        {
            var rows=index.Read<MainWindow.IndexedSection15[]>(keys[i]);
            if(rows!=null)cacheHits++;
            else rows=repository.ReadBook(works[i]).Sections.Select(s=>new MainWindow.IndexedSection15(s.Ref,s.Label,s.Ancient,s.Modern,s.English)).ToArray();
            repeatMatches+=Match(rows,query);
        }
        long repeatReadSearchMs=timer.ElapsedMilliseconds;
        if(firstMatches!=repeatMatches)throw new InvalidDataException("Search result count differs on repeat");
        process.Refresh();
        var report=new
        {
            scope=fixture?"SYNTHETIC CI FIXTURE — NOT PRODUCTION":"INSTALLED CORPUS — BOUNDED SAMPLE ONLY",
            runtime=System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            os=System.Runtime.InteropServices.RuntimeInformation.OSDescription,
            logicalProcessors=Environment.ProcessorCount,
            catalogueWorks=repository.Works.Count,sampleWorks=works.Length,
            distinctBundles=works.Select(w=>w.Bundle).Distinct(StringComparer.Ordinal).Count(),
            fingerprints=repository.EditionFingerprintCount,sectionCount,
            repositoryMs,firstKeysMs,repeatKeysMs,initialReadIndexSearchMs,repeatReadSearchMs,
            cacheHits,firstMatches,repeatMatches,
            elapsedMs=clock.ElapsedMilliseconds,processorMs=process.TotalProcessorTime.TotalMilliseconds,
            workingSetBytes=process.WorkingSet64,privateBytes=process.PrivateMemorySize64,
            managedBytes=GC.GetTotalMemory(false),handles=process.HandleCount
        };
        File.WriteAllText(output,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        CorpusSearchEvidence15.Run(Path.Combine(Path.GetDirectoryName(output)!,"Hellenika-WPF-search-evidence.json"));
    }
}
