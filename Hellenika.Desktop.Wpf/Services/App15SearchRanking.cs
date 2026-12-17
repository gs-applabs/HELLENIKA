using System.Globalization;
namespace Hellenika.Desktop.Wpf.Services;

// Rank only verified matches; deterministic ties, bounded memory.
internal static class App15SearchRanking
{
    static bool Word(char c)=>char.IsLetterOrDigit(c)||CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
    internal static int Score(string text,int start,int length,bool title,bool author,bool heading)
    {
        int end=start+length;
        bool whole=(start==0||!Word(text[start-1]))&&(end>=text.Length||!Word(text[end]));
        return 1+(whole?20:0)+(title?12:0)+(author?6:0)+(heading?3:0);
    }
}
internal sealed class App15TopResults<T>(int limit)
{
    readonly PriorityQueue<T,(int Score,long Tie)> queue=new();
    long order;
    internal long Total{get;private set;}
    internal void Add(T value,int score)
    {
        Total++;var priority=(score,-order++);
        if(queue.Count<limit){queue.Enqueue(value,priority);return;}
        if(queue.TryPeek(out _,out var lowest)&&priority.CompareTo(lowest)>0){queue.Dequeue();queue.Enqueue(value,priority);}
    }
    internal T[] Ranked()=>queue.UnorderedItems.OrderByDescending(x=>x.Priority.Score).ThenByDescending(x=>x.Priority.Tie).Select(x=>x.Element).ToArray();
}
