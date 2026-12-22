using System.IO;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

// The same scanner is used by the interactive reader and real-corpus QA.
internal static class CorpusScanner15
{
    internal sealed record Hit(string WorkId,string SectionRef,string Language,string Caption);
    internal static int FindMatch(string text,string query,bool wordMode,out int length)=>
        wordMode?App15WordIndex.Find(text,query,out length):TextSearch.Find(text,query,0,out length);
    internal static string LanguageCode(string label)=>label switch
    {
        "Αρχαίο"=>"grc","Νέα ελληνικά"=>"el","English"=>"en",_=>""
    };
    internal sealed record Result(Hit[] Hits,long Matches,int Done,int Total,int Failed,int Cached);
    internal static Result Scan(LibraryRepository repo,string cacheRoot,string query,bool wordMode,
        Func<WorkRecord,bool> includeWork,Func<string,bool> includeLanguage,
        CancellationToken token,IProgress<(int Done,int Total)>? report=null)
    {
        token.ThrowIfCancellationRequested();
        if(string.IsNullOrWhiteSpace(query)||wordMode&&!App15WordIndex.IsWord(query))
            throw new ArgumentException("Invalid corpus query",nameof(query));
        var index=new App15DiskTextIndex(cacheRoot);
        var hits=new App15TopResults<Hit>(300);int done=0,failed=0,cached=0;
        var queryWords=GreekAlphabet.Words(query);
        var scopedWorks=repo.Works.Where(includeWork).OrderByDescending(w=>GreekAlphabet.HasAll(w.SearchKey,queryWords)).ToArray();
        var progressClock=System.Diagnostics.Stopwatch.StartNew();
        foreach(var work in scopedWorks)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                string key=repo.SearchProjectionKey(work,token);
                var sections=index.Read<MainWindow.IndexedSection15[]>(key);
                if(sections!=null&&sections.All(s=>s!=null&&s.Ref!=null&&s.Label!=null&&s.Ancient!=null&&s.Modern!=null&&s.English!=null))cached++;
                else
                {
                    sections=repo.ReadBook(work).Sections.Select(s=>new MainWindow.IndexedSection15(s.Ref,s.Label,s.Ancient,s.Modern,s.English)).ToArray();
                    token.ThrowIfCancellationRequested();index.Write(key,sections);
                }
                bool title=TextSearch.Find(work.Title,query,0,out _)>=0,author=TextSearch.Find(work.AuthorName,query,0,out _)>=0;
                Dictionary<string,int[]>? postings=null;
                if(wordMode)
                {
                    string wordKey="word-v1:"+App15WordIndex.Revision+":"+key;
                    postings=index.Read<Dictionary<string,int[]>>(wordKey);
                    if(postings==null||!App15WordIndex.Valid(postings,sections.Length))
                    {
                        postings=App15WordIndex.Build(sections.Select(s=>new[]{s.Ancient,s.Modern,s.English}),token);
                        if(postings!=null){token.ThrowIfCancellationRequested();index.Write(wordKey,postings);}
                    }
                }
                foreach(int i in wordMode?App15WordIndex.Candidates(postings,query,sections.Length):Enumerable.Range(0,sections.Length))
                {
                    token.ThrowIfCancellationRequested();var s=sections[i];
                    Hit? best=null;int bestScore=-1;
                    foreach(var pair in new[]{("Αρχαίο",s.Ancient),("Νέα ελληνικά",s.Modern),("English",s.English)})
                    {
                        if(!includeLanguage(pair.Item1))continue;
                        int len;int at=FindMatch(pair.Item2,query,wordMode,out len);if(at<0||len<=0)continue;
                        int score=App15SearchRanking.Score(pair.Item2,at,len,title,author,TextSearch.Find(s.Label,query,0,out _)>=0);
                        if(score<=bestScore)continue;
                        int start=Math.Max(0,at-35),end=Math.Min(pair.Item2.Length,at+Math.Max(len,80));
                        best=new Hit(work.Id,s.Ref,LanguageCode(pair.Item1),$"{work.Title} · {s.Label} · {pair.Item1} — {pair.Item2[start..end]}");bestScore=score;
                    }
                    if(best!=null)hits.Add(best,bestScore);
                }
            }
            catch(Exception ex) when(ex is IOException or System.Text.Json.JsonException){failed++;}
            done++;
            // Keep the dispatcher responsive: a final report is always sent,
            // but a rapid scan need not enqueue thousands of UI updates.
            if(done==scopedWorks.Length||progressClock.ElapsedMilliseconds>=80)
            {
                report?.Report((done,scopedWorks.Length));
                progressClock.Restart();
            }
        }
        return new Result(hits.Ranked(),hits.Total,done,scopedWorks.Length,failed,cached);
    }
}
