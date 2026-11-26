using System.IO;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Local-only reading progress, notes and bookmarks. Nothing is uploaded.</summary>
public sealed class ReaderStateStore
{
    private static readonly string StatePath = Path.Combine(
        ProfilePaths.Root, "reader-state.json");
    private sealed class State
    {
        public string LastWork { get; set; } = "";
        public string LastSection { get; set; } = "";
        public string Mode { get; set; } = "Παράλληλα";
        public double FontSize { get; set; } = 20;
        public Dictionary<string,string> Positions { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string,HashSet<string>> Collections { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<ReadingHighlight> Highlights { get; set; } = [];
        public HashSet<string> Favorites { get; set; } = new(StringComparer.Ordinal);
        public HashSet<string> Bookmarks { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Notes { get; set; } = new(StringComparer.Ordinal);
    }
    private readonly State _state;
    private ReaderStateStore(State state) { _state = state; }
    public static ReaderStateStore Open()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                var parsed = JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath));
                if (parsed != null)
                {
                    parsed.Positions ??= new(StringComparer.Ordinal);
                    parsed.Favorites ??= new(StringComparer.Ordinal);
                    parsed.Highlights ??= [];
                    parsed.Collections = new Dictionary<string,HashSet<string>>(parsed.Collections ?? new(),StringComparer.OrdinalIgnoreCase);
                    parsed.Bookmarks ??= new(StringComparer.Ordinal);
                    parsed.Notes ??= new(StringComparer.Ordinal);
                    if(!string.IsNullOrEmpty(parsed.LastWork) && !string.IsNullOrEmpty(parsed.LastSection))
                        parsed.Positions.TryAdd(parsed.LastWork,parsed.LastSection);
                    return new ReaderStateStore(parsed);
                }
            }
        }
        catch (Exception) { /* Damaged preferences cannot prevent offline reading. */ }
        return new ReaderStateStore(new State());
    }
    public string LastWork => _state.LastWork;
    public string LastSection => _state.LastSection;
    public string PositionFor(string workId)=>_state.Positions.GetValueOrDefault(workId,"");
    public bool IsFavorite(string workId)=>_state.Favorites.Contains(workId);
    public void ToggleFavorite(string workId)
    {
        if(!_state.Favorites.Add(workId))_state.Favorites.Remove(workId);
        Save();
    }
    public IReadOnlyList<string> CollectionNames => _state.Collections.Keys.OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase).ToArray();
    public bool CollectionContains(string name,string workId)=>_state.Collections.TryGetValue(name,out var items)&&items!=null&&items.Contains(workId);
    public bool CreateCollection(string name)
    {
        name=name.Trim();
        if(name.Length==0||name.Length>80||_state.Collections.ContainsKey(name))return false;
        _state.Collections.Add(name,new(StringComparer.Ordinal));Save();return true;
    }
    public bool DeleteCollection(string name)
    {
        if(!_state.Collections.Remove(name))return false;
        Save();return true;
    }
    public bool ToggleCollectionWork(string name,string workId)
    {
        if(!_state.Collections.TryGetValue(name,out var items)||items==null)return false;
        if(!items.Add(workId))items.Remove(workId);
        Save();return true;
    }
    public IReadOnlyList<ReadingHighlight> HighlightsFor(string workId,string sectionRef)=>
        _state.Highlights.Where(h=>h!=null&&h.WorkId==workId&&h.SectionRef==sectionRef).ToArray();
    public void AddHighlight(ReadingHighlight mark)
    {
        _state.Highlights.Add(mark);Save();
    }
    public void RemoveHighlight(string id)
    {
        _state.Highlights.RemoveAll(h=>h!=null&&h.Id==id);Save();
    }
    public string Mode => _state.Mode;
    public double FontSize => _state.FontSize;
    public int BookmarkCount => _state.Bookmarks.Count;
    public bool IsBookmarked(string workId, string sectionRef) => _state.Bookmarks.Contains(Key(workId,sectionRef));
    public bool HasBookmarks(string workId) => _state.Bookmarks.Any(x=>x.StartsWith(workId+"::",StringComparison.Ordinal));
    public string GetNote(string workId, string sectionRef) => _state.Notes.GetValueOrDefault(Key(workId,sectionRef), "");
    public void ToggleBookmark(string workId, string sectionRef)
    {
        var key=Key(workId,sectionRef);
        if (!_state.Bookmarks.Add(key)) _state.Bookmarks.Remove(key);
        Save();
    }
    public void SaveNote(string workId, string sectionRef, string text)
    {
        var key=Key(workId,sectionRef);
        if (string.IsNullOrWhiteSpace(text)) _state.Notes.Remove(key);
        else _state.Notes[key]=text;
        Save();
    }
    public void SavePosition(string workId, string sectionRef, string mode, double fontSize)
    {
        _state.LastWork=workId; _state.LastSection=sectionRef;
        _state.Positions[workId]=sectionRef;
        _state.Mode=mode; _state.FontSize=fontSize;
        // Reading-position changes are buffered to avoid repeated writes to SSD.
    }
    public void Flush()
    {
        Save();
    }
    private static string Key(string workId, string sectionRef) => workId+"::"+sectionRef;
    private void Save()
    {
        try
        {
            var dir=Path.GetDirectoryName(StatePath)!;
            Directory.CreateDirectory(dir);
            var tmp=StatePath+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(tmp, JsonSerializer.Serialize(_state,new JsonSerializerOptions{WriteIndented=true}));
                File.Move(tmp,StatePath,true);
            } finally { if(File.Exists(tmp))File.Delete(tmp); }
        }
        catch (IOException) { /* Keep reading when profile or disk is read-only. */ }
        catch (UnauthorizedAccessException) { }
    }
}