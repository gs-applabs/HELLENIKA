using System.Globalization;
using System.Text.RegularExpressions;
namespace Hellenika.Desktop.Wpf.Services;

// Separate, explicitly selected whole-token mode. The normal substring search
// retains CompareInfo.IndexOf semantics without unsafe token-based exclusions.
internal static class App15WordIndex
{
    static readonly CompareInfo Greek=CultureInfo.GetCultureInfo("el-GR").CompareInfo;
    const CompareOptions Options=CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace;
    static readonly Regex Token=new(@"[\p{L}\p{Nd}][\p{L}\p{M}\p{Nd}]*",RegexOptions.CultureInvariant);
    const int MaxPostings=250_000;
    internal static bool IsWord(string query)=>Token.Match(query) is {Success:true} m&&m.Index==0&&m.Length==query.Length;
    internal static string Revision=>Greek.Version.FullVersion+":"+Greek.Version.SortId;
    static string Key(string value)=>Convert.ToBase64String(Greek.GetSortKey(value,Options).KeyData);
    internal static Dictionary<string,int[]>? Build(IEnumerable<string[]> sections,CancellationToken token)
    {
        var map=new Dictionary<string,List<int>>(StringComparer.Ordinal);int row=0,total=0;
        foreach(var texts in sections)
        {
            token.ThrowIfCancellationRequested();var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(string text in texts)
            foreach(Match m in Token.Matches(text))
            {
                token.ThrowIfCancellationRequested();
                if(!seen.Add(Key(m.Value)))continue;
                if(++total>MaxPostings)return null;
            }
            foreach(string key in seen)
            {
                if(!map.TryGetValue(key,out var list))map[key]=list=new();
                list.Add(row);
            }
            row++;
        }
        return map.ToDictionary(x=>x.Key,x=>x.Value.ToArray(),StringComparer.Ordinal);
    }
    internal static bool Valid(Dictionary<string,int[]> map,int count)
    {
        long total=0;
        foreach(var p in map)
        {
            if(p.Value==null||p.Value.Length==0)return false;
            total+=p.Value.Length;if(total>MaxPostings)return false;
            int last=-1;foreach(int i in p.Value){if(i<=last||i>=count)return false;last=i;}
        }
        return true;
    }
    internal static IEnumerable<int> Candidates(Dictionary<string,int[]>? map,string query,int count)
        =>map==null?Enumerable.Range(0,count):map.TryGetValue(Key(query),out var hits)?hits:Array.Empty<int>();
    internal static int Find(string text,string query,out int length)
    {
        length=0;
        foreach(Match m in Token.Matches(text))
            if(Greek.Compare(m.Value,query,Options)==0){length=m.Length;return m.Index;}
        return -1;
    }
}
