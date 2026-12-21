using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Local-only reading progress, notes and bookmarks. Nothing is uploaded.</summary>
public sealed class ReaderStateStore
{
    private sealed class State
    {
        public List<string> RecentWorks {get;set;}=[];
        public string LastWork { get; set; } = "";
        public string LastSection { get; set; } = "";
        public string Mode { get; set; } = "Παράλληλα";
        public double FontSize { get; set; } = 20;
        public ReaderPanelLayout15 PanelLayout15 { get; set; } = new();
        public List<NamedReaderLayout15> NamedLayouts15 { get; set; } = [];
        public Dictionary<string,string> Positions { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string,HashSet<string>> Collections { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<ReadingHighlight> Highlights { get; set; } = [];
        public HashSet<string> Favorites { get; set; } = new(StringComparer.Ordinal);
        public HashSet<string> Bookmarks { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Notes { get; set; } = new(StringComparer.Ordinal);
    }
    private readonly State _state;
    private readonly string _path;
    private const long MaxProfileBytes = 16L * 1024 * 1024;
    private string? _loadedHash; // exact primary bytes observed at open or last successful save
    private bool _dirty;
    private bool _blocked; // an existing profile that cannot be read or set aside is never overwritten
    /// <summary>Set when the profile on disk was damaged or unreadable at start-up.</summary>
    public string LoadWarning {get;private set;}="";
    /// <summary>Empty after a successful write.</summary>
    public string SaveError {get;private set;}="";
    public bool HasUnsavedChanges=>_dirty;
    public event Action? StatusChanged;
    private ReaderStateStore(State state,string path) { _state = state; _path = path; }
    private enum LoadProblem { None, Missing, Damaged, Unreadable }
    public static ReaderStateStore Open(string? path=null)
    {
        path=Path.GetFullPath(path??Path.Combine(ProfilePaths.Root,"reader-state.json"));
        // Recovery can rename a corrupt primary. Take the same cross-process
        // lease as Save before inspecting or moving it, so a concurrent writer
        // cannot replace the inspected file before recovery sets it aside.
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            using var lease=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            return OpenUnderLease(path);
        }
        catch(IOException){return Blocked(path);}
        catch(UnauthorizedAccessException){return Blocked(path);}
    }
    private static ReaderStateStore OpenUnderLease(string path)
    {
        var current=TryLoad(path,out var problem,out var hash);
        if(current!=null)return new ReaderStateStore(current,path){_loadedHash=hash};
        if(problem==LoadProblem.Unreadable)return Blocked(path);
        string warning="";
        if(problem==LoadProblem.Damaged)
        {
            if(SetAside(path) is not { } kept)return Blocked(path);
            warning=$"Το αρχείο σημειώσεων και ρυθμίσεων ήταν κατεστραμμένο. Διατηρήθηκε ως «{kept}». ";
        }
        string backup=path+".bak";
        var previous=TryLoad(backup,out var backupProblem,out _);
        if(previous!=null)
            return new ReaderStateStore(previous,path){_dirty=true,
                LoadWarning=(warning.Length>0?warning:"Έλειπε το αρχείο σημειώσεων. ")+"Επαναφέρθηκε το τελευταίο αντίγραφο ασφαλείας."};
        if(backupProblem==LoadProblem.Unreadable)return Blocked(path);
        if(backupProblem==LoadProblem.Damaged&&SetAside(backup)==null)return Blocked(path);
        return new ReaderStateStore(new State(),path){LoadWarning=warning.Length>0?warning+"Δεν υπάρχει χρησιμοποιήσιμο αντίγραφο ασφαλείας.":""};
    }
    private static ReaderStateStore Blocked(string path)=>new(new State(),path){_blocked=true,
        LoadWarning="Δεν ήταν δυνατή η ανάγνωση των αποθηκευμένων σημειώσεων. Για να μη χαθούν, δεν θα γραφτεί τίποτα πάνω τους: κλείστε την εφαρμογή και δοκιμάστε ξανά ("+path+")."};
    private static string? SetAside(string path)
    {
        string kept=path+".damaged-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        try{File.Move(path,kept);return Path.GetFileName(kept);}
        catch(IOException){return null;}
        catch(UnauthorizedAccessException){return null;}
    }
    // Accept older UTF-8 BOM files without changing the exact-byte save lease.
    private static JsonDocument ParseProfile(byte[] bytes)
    {
        int start=bytes.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF})?3:0;
        try{return JsonDocument.Parse(new System.Text.UTF8Encoding(false,true).GetString(bytes,start,bytes.Length-start));}
        catch(System.Text.DecoderFallbackException ex){throw new JsonException("Μη έγκυρο UTF-8 στο προφίλ ανάγνωσης.",ex);}
    }
    private static State? TryLoad(string path,out LoadProblem problem,out string? hash)
    {
        problem=LoadProblem.None;
        hash=null;
        byte[] json;
        try
        {
            using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(input.Length>MaxProfileBytes){problem=LoadProblem.Unreadable;return null;}
            json=new byte[(int)input.Length];
            input.ReadExactly(json);
            if(input.ReadByte()!=-1){problem=LoadProblem.Unreadable;return null;}
            hash=Convert.ToHexString(SHA256.HashData(json));
        }
        catch(FileNotFoundException){problem=LoadProblem.Missing;return null;}
        catch(DirectoryNotFoundException){problem=LoadProblem.Missing;return null;}
        catch(IOException){problem=LoadProblem.Unreadable;return null;}
        catch(UnauthorizedAccessException){problem=LoadProblem.Unreadable;return null;}
        try
        {
            using var document=ParseProfile(json);
            RejectDuplicateProperties(document.RootElement);
            // Do not mistake unrelated JSON for an empty, valid reader profile.
            if(document.RootElement.ValueKind!=JsonValueKind.Object||
               !document.RootElement.TryGetProperty(nameof(State.LastWork),out _)||
               !document.RootElement.TryGetProperty(nameof(State.Notes),out var notes)||
               (notes.ValueKind!=JsonValueKind.Object&&notes.ValueKind!=JsonValueKind.Null))
            {problem=LoadProblem.Damaged;return null;}
            var parsed = document.RootElement.Deserialize<State>();
            if (parsed != null)
            {
                parsed.RecentWorks=(parsed.RecentWorks??[]).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).Take(50).ToList();
                parsed.Positions ??= new(StringComparer.Ordinal);
                parsed.Favorites ??= new(StringComparer.Ordinal);
                parsed.Highlights ??= [];
                parsed.Collections = new Dictionary<string,HashSet<string>>(parsed.Collections ?? new(),StringComparer.OrdinalIgnoreCase);
                parsed.Bookmarks ??= new(StringComparer.Ordinal);
                parsed.Notes ??= new(StringComparer.Ordinal);
                parsed.FontSize = double.IsFinite(parsed.FontSize) ? Math.Clamp(parsed.FontSize,12,48) : 20;
                parsed.PanelLayout15=(parsed.PanelLayout15??new()).Normalize();
                parsed.NamedLayouts15=NamedReaderLayout15.Normalize(parsed.NamedLayouts15);
                if(!string.IsNullOrEmpty(parsed.LastWork) && !string.IsNullOrEmpty(parsed.LastSection))
                    parsed.Positions.TryAdd(parsed.LastWork,parsed.LastSection);
                return parsed;
            }
        }
        catch (Exception) { /* Any unusable content counts as damaged; the file itself is kept. */ }
        problem=LoadProblem.Damaged;return null;
    }
    public IReadOnlyList<string> RecentWorkIds=>_state.RecentWorks.ToArray();
    public void RecordOpened(string workId)
    {
        if(string.IsNullOrWhiteSpace(workId))return;
        _state.RecentWorks.RemoveAll(x=>x==workId);
        _state.RecentWorks.Insert(0,workId);
        if(_state.RecentWorks.Count>50)_state.RecentWorks.RemoveRange(50,_state.RecentWorks.Count-50);
        _dirty=true;
    }
    internal PersonalReference15[] PersonalReferences15()
    {
        var result=new List<PersonalReference15>();
        void Add(string key,string kind)
        {
            int i=key.IndexOf("::",StringComparison.Ordinal);
            result.Add(new(i<0?key:key[..i],i<0?"":key[(i+2)..],kind,null));
        }
        foreach(var key in _state.Notes.Keys)Add(key,"Σημείωση");
        foreach(var key in _state.Bookmarks)if(key!=null)Add(key,"Σελιδοδείκτης");
        foreach(var pair in _state.Positions)result.Add(new(pair.Key,pair.Value??"","Θέση",null));
        foreach(var mark in _state.Highlights)if(mark!=null)result.Add(new(mark.WorkId??"",mark.SectionRef??"","Επισήμανση",mark));
        return result.ToArray();
    }
    public string LastWork => _state.LastWork;
    public string LastSection => _state.LastSection;
    public string PositionFor(string workId)=>_state.Positions.GetValueOrDefault(workId,"")??"";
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
    public bool CopyCollection(string source,string destination,bool rename)
    {
        destination=destination.Trim();
        if(destination.Length is <1 or >80 || !_state.Collections.TryGetValue(source,out var items) || items==null ||
            _state.Collections.ContainsKey(destination))return false;
        // A copy must have an independent membership set; renaming must keep all IDs.
        _state.Collections.Add(destination,new HashSet<string>(items,StringComparer.Ordinal));
        if(rename)_state.Collections.Remove(source);
        Save();return true;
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
        // A damaged or imported profile may contain repeated identifiers.
        // Never remove several personal records as a side effect of one action.
        var matches=_state.Highlights.Where(h=>h!=null&&h.Id==id).Take(2).ToArray();
        if(matches.Length!=1)return;
        _state.Highlights.Remove(matches[0]);Save();
    }
    internal ReaderPanelLayout15 PanelLayout15=>_state.PanelLayout15;
    internal IReadOnlyList<NamedReaderLayout15> NamedLayouts15=>_state.NamedLayouts15.ToArray();
    internal bool StoreNamedLayout15(string name,ReaderPanelLayout15 layout,bool replaceExisting)
    {
        if(NamedReaderLayout15.ValidName(name) is not string valid)return false;
        int index=_state.NamedLayouts15.FindIndex(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Name,valid));
        if(index>=0&&!replaceExisting)return false;
        if(index<0&&_state.NamedLayouts15.Count>=NamedReaderLayout15.Maximum)return false;
        var entry=new NamedReaderLayout15(valid,layout.Normalize());
        if(index>=0)_state.NamedLayouts15[index]=entry;
        else _state.NamedLayouts15.Add(entry);
        _dirty=true;
        return true;
    }
    internal bool RemoveNamedLayout15(string name)
    {
        int index=_state.NamedLayouts15.FindIndex(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Name,name));
        if(index<0)return false;
        _state.NamedLayouts15.RemoveAt(index);_dirty=true;return true;
    }
    internal void SetPanelLayout15(ReaderPanelLayout15 layout)
    {
        layout=layout.Normalize();
        if(_state.PanelLayout15==layout)return;
        _state.PanelLayout15=layout;
        _dirty=true;
    }
    public string Mode => _state.Mode;
    public double FontSize => _state.FontSize;
    public int BookmarkCount => _state.Bookmarks.Count;
    public bool IsBookmarked(string workId, string sectionRef) => _state.Bookmarks.Contains(Key(workId,sectionRef));
    public bool HasBookmarks(string workId) => _state.Bookmarks.Any(x=>x!=null&&x.StartsWith(workId+"::",StringComparison.Ordinal));
    public string GetNote(string workId, string sectionRef) => _state.Notes.GetValueOrDefault(Key(workId,sectionRef), "")??"";
    public void ToggleBookmark(string workId, string sectionRef)
    {
        var key=Key(workId,sectionRef);
        if (!_state.Bookmarks.Add(key)) _state.Bookmarks.Remove(key);
        Save();
    }
    public bool SaveNote(string workId, string sectionRef, string text)
    {
        var key=Key(workId,sectionRef);
        if (string.IsNullOrWhiteSpace(text)) _state.Notes.Remove(key);
        else _state.Notes[key]=text;
        return Save();
    }
    public void SavePosition(string workId, string sectionRef, string mode, double fontSize)
    {
        if(_state.LastWork==workId && _state.LastSection==sectionRef && _state.Mode==mode && _state.FontSize==fontSize)return;
        _state.LastWork=workId; _state.LastSection=sectionRef;
        _state.Positions[workId]=sectionRef;
        _state.Mode=mode; _state.FontSize=fontSize;
        // Reading-position changes are buffered; the periodic autosave writes them.
        _dirty=true;
    }
    /// <summary>Writes pending changes. False when they are still only in memory.</summary>
    public bool Flush() => !_dirty || Save();

    /// <summary>Explicit local snapshot of the current in-memory reader profile,
    /// including unsaved edits when the live profile cannot be written.</summary>
    public void ExportSnapshot(string destination)
    {
        string target=Path.GetFullPath(destination);
        string root=Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(Path.GetFullPath(_path))!)+Path.DirectorySeparatorChar;
        if(target.StartsWith(root,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Επιλέξτε φάκελο εκτός του ενεργού προφίλ ανάγνωσης.");
        if(!Path.GetExtension(target).Equals(".json",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Το αντίγραφο πρέπει να έχει επέκταση .json.");
        var temp=Path.Combine(Path.GetDirectoryName(target)!,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(output,_state,new JsonSerializerOptions{WriteIndented=true});
                if(output.Length>MaxProfileBytes)throw new IOException("Το αντίγραφο υπερβαίνει το όριο μεγέθους.");
                output.Flush(true);
            }
            File.Move(temp,target,overwrite:true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    // Additive recovery: existing values always win, no deletion or replacement.
    public (int Added,int Conflicts,bool Saved) MergeSnapshot(string source)
    {
        State incoming;
        using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if(input.Length>MaxProfileBytes)throw new IOException("Υπερβολικά μεγάλο αντίγραφο.");
            var bytes=new byte[(int)input.Length];input.ReadExactly(bytes);if(input.ReadByte()!=-1)throw new IOException("Το αντίγραφο άλλαξε κατά την ανάγνωση.");
            using var doc=ParseProfile(bytes);
            RejectDuplicateProperties(doc.RootElement);
            if(doc.RootElement.ValueKind!=JsonValueKind.Object||!doc.RootElement.TryGetProperty("LastWork",out _)||!doc.RootElement.TryGetProperty("Notes",out var notes)||notes.ValueKind!=JsonValueKind.Object)
                throw new InvalidDataException("Δεν αναγνωρίζεται αντίγραφο HELLENIKA.");
            incoming=doc.RootElement.Deserialize<State>()??throw new InvalidDataException("Μη αναγνώσιμο αντίγραφο.");
        }
        incoming.Notes??=new();incoming.Positions??=new();incoming.Favorites??=new();incoming.Bookmarks??=new();incoming.Collections??=new();incoming.Highlights??=[];
        incoming.NamedLayouts15=NamedReaderLayout15.Normalize(incoming.NamedLayouts15);
        // Stage additive recovery before touching live notes. Two individually
        // valid profiles may exceed the same 16 MiB limit when combined.
        var options=new JsonSerializerOptions{WriteIndented=true};
        var baseline=JsonSerializer.SerializeToUtf8Bytes(_state,options);
        if(baseline.LongLength>MaxProfileBytes)throw new IOException("Το ενεργό προφίλ υπερβαίνει το όριο μεγέθους.");
        var staged=JsonSerializer.Deserialize<State>(baseline)??throw new InvalidDataException("Μη αναγνώσιμο ενεργό προφίλ.");
        staged.Collections=new Dictionary<string,HashSet<string>>(staged.Collections,StringComparer.OrdinalIgnoreCase);
        int added=0,conflicts=0;
        void MergeMap(Dictionary<string,string> target,Dictionary<string,string> from)
        {foreach(var pair in from){if(string.IsNullOrWhiteSpace(pair.Key)||pair.Value==null)continue;if(target.TryAdd(pair.Key,pair.Value))added++;else if(target[pair.Key]!=pair.Value)conflicts++;}}
        void MergeSet(HashSet<string> target,IEnumerable<string> from)
        {foreach(var value in from)if(!string.IsNullOrWhiteSpace(value)&&target.Add(value))added++;}
        MergeMap(staged.Notes,incoming.Notes);MergeMap(staged.Positions,incoming.Positions);
        MergeSet(staged.Favorites,incoming.Favorites);MergeSet(staged.Bookmarks,incoming.Bookmarks);
        foreach(var pair in incoming.Collections)
        {
            if(string.IsNullOrWhiteSpace(pair.Key)||pair.Value==null)continue;
            if(!staged.Collections.TryGetValue(pair.Key,out var set)||set==null){staged.Collections[pair.Key]=set=new(StringComparer.Ordinal);added++;}
            MergeSet(set,pair.Value);
        }
        // Layout names are case-insensitive, existing settings always win.
        foreach(var layout in incoming.NamedLayouts15)
        {
            var existing=staged.NamedLayouts15.FirstOrDefault(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Name,layout.Name));
            if(existing!=null)
            {
                if(existing.Layout!=layout.Layout)conflicts++;
            }
            else if(staged.NamedLayouts15.Count<NamedReaderLayout15.Maximum)
            {staged.NamedLayouts15.Add(layout);added++;}
            else conflicts++;
        }
        // Index identities once so large personal libraries do not perform
        // a full highlight scan for every imported annotation.
        var existingMarks=staged.Highlights.Where(x=>x!=null&&!string.IsNullOrWhiteSpace(x.Id))
            .GroupBy(x=>x.Id,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Take(2).ToArray(),StringComparer.Ordinal);
        foreach(var mark in incoming.Highlights)
        {
            if(mark==null||string.IsNullOrWhiteSpace(mark.Id))continue;
            if(!existingMarks.TryGetValue(mark.Id,out var existing))
            {staged.Highlights.Add(mark);existingMarks.Add(mark.Id,new[]{mark});added++;}
            else if(existing.Length!=1||!Equals(existing[0],mark))conflicts++;
        }
        if(JsonSerializer.SerializeToUtf8Bytes(staged,options).LongLength>MaxProfileBytes)
            throw new IOException("Η συγχώνευση υπερβαίνει το όριο μεγέθους. Δεν εφαρμόστηκε καμία αλλαγή.");
        if(added>0)
        {
            _state.Notes=staged.Notes;_state.Positions=staged.Positions;
            _state.Favorites=staged.Favorites;_state.Bookmarks=staged.Bookmarks;
            _state.Collections=staged.Collections;_state.Highlights=staged.Highlights;
            _state.NamedLayouts15=staged.NamedLayouts15;
        }
        return (added,conflicts,added==0?Flush():Save());
    }
    private static void RejectDuplicateProperties(JsonElement element)
    {
        if(element.ValueKind==JsonValueKind.Object)
        {
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var p in element.EnumerateObject()){if(!names.Add(p.Name))throw new JsonException("Διπλό κλειδί στο αντίγραφο.");RejectDuplicateProperties(p.Value);}
        }
        else if(element.ValueKind==JsonValueKind.Array)foreach(var child in element.EnumerateArray())RejectDuplicateProperties(child);
    }
    private static string Key(string workId, string sectionRef) => workId+"::"+sectionRef;
    private bool Save()
    {
        _dirty=true;
        if(_blocked)return Report("Οι αλλαγές δεν αποθηκεύονται, γιατί το υπάρχον αρχείο σημειώσεων δεν διαβάστηκε.");
        try
        {
            var dir=Path.GetDirectoryName(_path)!;
            Directory.CreateDirectory(dir);
            // Serialize cooperating instances and compare the exact profile read
            // at open; never overwrite another reader's newer notes.
            using var lease=new FileStream(_path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            string? actual=null;
            try
            {
                using var live=new FileStream(_path,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(live.Length>MaxProfileBytes)return Report("Το αρχείο σημειώσεων είναι υπερβολικά μεγάλο. Δεν αντικαταστάθηκε.");
                actual=Convert.ToHexString(SHA256.HashData(live));
            }
            catch(FileNotFoundException){}
            if(!string.Equals(actual,_loadedHash,StringComparison.Ordinal))
                return Report("Οι σημειώσεις άλλαξαν σε άλλη συνεδρία. Οι αλλαγές παραμένουν στη μνήμη· δεν αντικαταστάθηκε το αρχείο.");
            var tmp=_path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    JsonSerializer.Serialize(stream,_state,new JsonSerializerOptions{WriteIndented=true});
                    if(stream.Length>MaxProfileBytes)throw new IOException("Υπερβολικά μεγάλο αρχείο σημειώσεων.");
                    stream.Flush(true);
                }
                string nextHash;
                using(var staged=File.OpenRead(tmp))nextHash=Convert.ToHexString(SHA256.HashData(staged));
                // Replace keeps the previous good profile as .bak.
                if(File.Exists(_path))File.Replace(tmp,_path,_path+".bak");
                else File.Move(tmp,_path);
                _loadedHash=nextHash;
            } finally { if(File.Exists(tmp))File.Delete(tmp); }
            _dirty=false;
            return Report("");
        }
        catch (IOException ex) { return Report("Δεν αποθηκεύτηκαν οι αλλαγές: "+ex.Message); }
        catch (UnauthorizedAccessException ex) { return Report("Δεν αποθηκεύτηκαν οι αλλαγές: "+ex.Message); }
    }
    private bool Report(string error)
    {
        if(SaveError!=error){SaveError=error;StatusChanged?.Invoke();}
        return error.Length==0;
    }
}