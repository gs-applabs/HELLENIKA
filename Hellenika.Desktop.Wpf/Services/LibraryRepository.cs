using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;
namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Read-only offline archive. No HTTP, background data synchronization, or cloud dependency.</summary>
public sealed class LibraryRepository : IDisposable
{
    private readonly ZipArchive _archive;
    private readonly TranslationDeltaOverlay _translationDeltas;
    public int TranslationPass => _translationDeltas.Pass;
    public int IntegratedTranslationCount => _translationDeltas.Count;
    public int IntegratedEnglishCount => _translationDeltas.EnglishCount;
    private readonly Dictionary<string, BitmapImage?> _artCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _artLru = new();
    private const int MaxCachedArt = 40;
    private string _sealFile="delphic-epsilon-series.jpg";
    private readonly Dictionary<string, string> _specific = new();
    private readonly Dictionary<string, string> _themes = new();
    private readonly Dictionary<string, string> _genres = new();
    private readonly Dictionary<string, string> _scenes = new();
    private readonly Dictionary<string, string> _portraits = new();
    private readonly Dictionary<string, string[]> _backcovers = new();
    private readonly Dictionary<(string Work,string Ref),string> _sectionEditorialNotes = new();
    private readonly Dictionary<string, string> _editorialScenes = new();
    public IReadOnlyList<WorkRecord> Works { get; }
    // Physical membership of the installed archive, not a remote manifest.
    public bool HasInstalledEdition(WorkRecord work)=>!string.IsNullOrWhiteSpace(work.Bundle)&&
        _archive.GetEntry("editions/"+work.Bundle+".json") is {Length:>0};

    public LibraryRepository(Stream source) : this(source, true) { }

    // Only the friend test assembly may explicitly construct an isolated test catalogue.
    internal LibraryRepository(Stream source, bool includeEmbeddedTranslations)
    {
        if (!source.CanSeek)
        {
            var memory = new MemoryStream();
            source.CopyTo(memory); source.Dispose(); memory.Position = 0; source = memory;
        }
        _archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen:false);
        using var catalog = ReadJson("catalog.json");
        try { _translationDeltas = includeEmbeddedTranslations ? TranslationDeltaOverlay.Load(_archive,catalog.RootElement) : new TranslationDeltaOverlay(); }
        catch { _archive.Dispose(); throw; }
        var authors = new Dictionary<string, string>();
        foreach (var author in catalog.RootElement.GetProperty("authors").EnumerateObject())
            authors[author.Name] = GetString(author.Value, "name") ?? author.Name;
        var works = new List<WorkRecord>(4067);
        foreach (var work in catalog.RootElement.GetProperty("works").EnumerateArray())
        {
            string aid = GetString(work, "author") ?? "";
            int total = GetNestedInt(work, "translationCoverage", "el", "total");
            int translated = GetNestedInt(work, "translationCoverage", "el", "translated");
            // Legacy works may only expose fullTranslation and directGreekSections.
            if (total == 0)
            {
                translated = GetInt(work, "directGreekSections");
                if (GetNestedBool(work, "fullTranslation", "el")) total = translated;
            }
            translated += _translationDeltas.CountFor(GetString(work,"id") ?? "");
            works.Add(new WorkRecord {
                Id = GetString(work, "id") ?? "", Title = _translationDeltas.TitleFor(GetString(work,"id") ?? "",GetString(work,"title") ?? ""), AuthorId = aid,
                AuthorName = authors.GetValueOrDefault(aid, aid), Genre = GetString(work, "genre") ?? "",
                Bundle = GetString(work, "bundle") ?? "", EnglishTitle = _translationDeltas.EnglishTitleFor(GetString(work,"id") ?? "",GetString(work,"en")), RelatedWorkId = GetString(work,"relatedWork"),
                GreekTranslated = translated, GreekTotal = total,
                EnglishTranslated = GetNestedInt(work, "translationCoverage", "en", "translated") + _translationDeltas.EnglishCountFor(GetString(work,"id") ?? ""),
                EnglishTotal = GetNestedInt(work, "translationCoverage", "en", "total")
            });
        }
        Works = works;
        using var covers = ReadJson("cover-designs.json");
        if(covers.RootElement.TryGetProperty("seal",out var seal))_sealFile=GetString(seal,"file")??_sealFile;
        ParseStringMap(covers.RootElement, "specific", _specific);
        ParseStringMap(covers.RootElement, "themes", _themes);
        ParseStringMap(covers.RootElement, "genres", _genres);
        if (covers.RootElement.TryGetProperty("scenes", out var sceneMap))
            foreach (var p in sceneMap.EnumerateObject()) _scenes[p.Name] = GetString(p.Value, "file") ?? "";
        if (covers.RootElement.TryGetProperty("portraits", out var portraitMap))
            foreach (var p in portraitMap.EnumerateObject()) _portraits[p.Name] = GetString(p.Value, "file") ?? "";
        var editorial = _archive.Entries.Where(x => x.FullName.StartsWith("editorial/backcovers-v", StringComparison.Ordinal) && x.FullName.EndsWith(".json", StringComparison.Ordinal))
            .OrderBy(x => ParseVersion(x.FullName)).ThenBy(x=>x.FullName,StringComparer.Ordinal);
        // Editorial snapshots can be incomplete. Preserve valid older entries,
        // while allowing newer, complete two-paragraph entries to supersede them.
        foreach (var snapshot in editorial)
        {
            using var doc = ReadJson(snapshot.FullName);
            if(!doc.RootElement.TryGetProperty("entries",out var entries)||entries.ValueKind!=JsonValueKind.Object)continue;
            foreach (var p in entries.EnumerateObject())
            {
                if(!p.Value.TryGetProperty("paragraphs",out var items)||items.ValueKind!=JsonValueKind.Array)continue;
                var paragraphs=items.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()??"").ToArray();
                if(paragraphs.Length==2&&paragraphs.All(x=>!string.IsNullOrWhiteSpace(x)))
                    _backcovers[p.Name]=paragraphs;
            }
        }
        if(includeEmbeddedTranslations) LoadEditorialSupplements();
    }
    private void LoadEditorialSupplements()
    {
        var assembly=typeof(LibraryRepository).Assembly;
        var works=Works.ToDictionary(w=>w.Id,StringComparer.Ordinal);
        foreach(var name in assembly.GetManifestResourceNames()
            .Where(n=>n.StartsWith("Hellenika.Editorial.backcovers-E",StringComparison.Ordinal)&&n.EndsWith(".json",StringComparison.Ordinal))
            .OrderBy(n=>n,StringComparer.Ordinal))
        {
            using var stream=assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("Missing editorial resource "+name);
            using var doc=JsonDocument.Parse(stream);
            foreach(var entry in doc.RootElement.GetProperty("entries").EnumerateObject())
            {
                if(!works.TryGetValue(entry.Name,out var work))continue; // isolated CI fixture
                if(GetString(entry.Value,"author_id")!=work.AuthorId||GetString(entry.Value,"bundle")!=work.Bundle)
                    throw new InvalidDataException("Editorial edition identity mismatch: "+entry.Name);
                var paragraphs=entry.Value.GetProperty("paragraphs").EnumerateArray().Select(p=>p.GetString()??"").ToArray();
                if(paragraphs.Length!=2||paragraphs.Any(string.IsNullOrWhiteSpace))
                    throw new InvalidDataException("Invalid two-paragraph supplement: "+entry.Name);
                if(entry.Value.TryGetProperty("replace_existing_synopsis",out var replace) && replace.ValueKind==JsonValueKind.True)
                    _backcovers[entry.Name]=paragraphs;
                else
                    _backcovers.TryAdd(entry.Name,paragraphs);
                if(entry.Value.TryGetProperty("section_notes",out var sectionNotes))
                {
                    using var edition=ReadJson("editions/"+work.Bundle+".json");
                    var originals=edition.RootElement.GetProperty("sections").EnumerateArray().ToDictionary(s=>GetString(s,"ref")??"",StringComparer.Ordinal);
                    if(sectionNotes.GetArrayLength()!=originals.Count)
                        throw new InvalidDataException("Incomplete editorial apparatus: "+work.Id);
                    foreach(var note in sectionNotes.EnumerateArray())
                    {
                        string reference=GetString(note,"ref")??"";
                        string? el=GetString(note,"el"), en=GetString(note,"en");
                        if(!originals.TryGetValue(reference,out var original)||GetString(original,"label")!=GetString(note,"label")||
                           string.IsNullOrWhiteSpace(el)||string.IsNullOrWhiteSpace(en)||
                           GetString(note,"status")!="AI_EDITORIAL_REVIEWED_INDEPENDENT_REVIEW_PENDING")
                            throw new InvalidDataException("Invalid section note: "+work.Id+":"+reference);
                        string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(GetString(original,"grc")??""))).ToLowerInvariant();
                        if(hash!=GetString(note,"source_grc_sha256")||
                            !_sectionEditorialNotes.TryAdd((work.Id,reference),"Ελληνικά: "+el+"\n\nEnglish: "+en))
                            throw new InvalidDataException("Section note source mismatch or duplicate: "+work.Id+":"+reference);
                    }
                }
                if(GetString(entry.Value,"thematic_asset") is {} file&&!_specific.ContainsKey(entry.Name)&&!_themes.ContainsKey(entry.Name))
                {
                    if(Path.GetFileName(file)!=file||!_scenes.Values.Contains(file,StringComparer.OrdinalIgnoreCase)||
                        (_archive.GetEntry("art/"+file)==null&&_archive.GetEntry("art/"+Path.ChangeExtension(file,".webp"))==null))
                        throw new InvalidDataException("Unverified thematic artwork: "+file);
                    _editorialScenes.TryAdd(entry.Name,file);
                }
            }
        }
    }
    private static Version ParseVersion(string name)
    {
        var m = System.Text.RegularExpressions.Regex.Match(name, @"v(\d+)\.(\d+)");
        return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : new Version(0,0);
    }
    private static void ParseStringMap(JsonElement root, string key, Dictionary<string,string> target)
    {
        if(root.TryGetProperty(key,out var obj)) foreach(var x in obj.EnumerateObject()) if(x.Value.ValueKind==JsonValueKind.String) target[x.Name]=x.Value.GetString()??"";
    }
    private static string? GetString(JsonElement obj,string property) => obj.ValueKind==JsonValueKind.Object && obj.TryGetProperty(property,out var val) && val.ValueKind==JsonValueKind.String ? val.GetString() : null;
    private static int GetInt(JsonElement obj,string property) => obj.ValueKind==JsonValueKind.Object && obj.TryGetProperty(property,out var val) && val.TryGetInt32(out int n) ? n:0;
    private static int GetNestedInt(JsonElement obj,string key1,string key2,string key3) => obj.TryGetProperty(key1,out var a)&&a.TryGetProperty(key2,out var b)&&b.TryGetProperty(key3,out var c)&&c.TryGetInt32(out var n) ? n:0;
    private static bool GetNestedBool(JsonElement obj,string key1,string key2) => obj.TryGetProperty(key1,out var a)&&a.TryGetProperty(key2,out var b)&&b.ValueKind==JsonValueKind.True;
    private JsonDocument ReadJson(string name)
    {
        var entry = _archive.GetEntry(name) ?? throw new InvalidDataException("Λείπει αρχείο: " + name);
        using var s=entry.Open(); return JsonDocument.Parse(s);
    }
    // The approved Γ layout needs only the authentic embedded emblem and
    // the catalogue's verified author portrait. Historical scenes are not
    // decoded by normal library, preview, export or print navigation.
    internal void PrepareCover(WorkRecord work)
    {
        var emblem=SeriesCoverAssets.Emblem;
        if(ReferenceEquals(work.SeriesSeal,emblem))return;
        work.AuthorPortrait??=PortraitFor(work);
        work.SeriesSeal=emblem;
    }

    // Historical artwork lookup retained for source verification and archival tooling.
    public BitmapImage? CoverFor(WorkRecord work)
    {
        work.SeriesSeal??=ImageByName(_sealFile);
        work.AuthorPortrait??=PortraitFor(work);
        bool exact=_specific.ContainsKey(work.Id);
        bool thematic=_themes.ContainsKey(work.Id)||_editorialScenes.ContainsKey(work.Id);
        work.IllustrationCaption=exact?"ΕΙΚΟΝΟΓΡΑΦΗΣΗ ΕΡΓΟΥ":thematic?"ΘΕΜΑΤΙΚΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ":"ΓΕΝΙΚΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ ΣΕΙΡΑΣ";
        var theme = _specific.GetValueOrDefault(work.Id) ?? _themes.GetValueOrDefault(work.Id) ?? _genres.GetValueOrDefault(work.Genre) ?? "lyceum";
        var file = _editorialScenes.GetValueOrDefault(work.Id) ?? _scenes.GetValueOrDefault(theme) ?? "lyceum.jpg";
        return ImageByName(file);
    }
    public BitmapImage? PortraitFor(WorkRecord work)
    {
        if(!_portraits.TryGetValue(work.AuthorId,out var file)||string.IsNullOrWhiteSpace(file)||
           string.Equals(Path.ChangeExtension(file,null),Path.ChangeExtension(_sealFile,null),StringComparison.OrdinalIgnoreCase))
            return null;
        return ImageByName(file);
    }
    private BitmapImage? ImageByName(string file)
    {
        if (_artCache.TryGetValue(file,out var cached))
        {
            _artLru.Remove(file); _artLru.AddLast(file); return cached;
        }
        // Prefer WebP siblings while preserving original source/credit references.
        var preferred="art/"+Path.ChangeExtension(file,".webp");
        var entry=_archive.GetEntry(preferred) ?? _archive.GetEntry("art/"+file);
        BitmapImage? image=null;
        if(entry!=null)
        {
            if(entry.Length<=0 || entry.Length>16*1024*1024) throw new InvalidDataException("Invalid artwork size: "+entry.FullName);
            using var stream=entry.Open(); using var bytes=new MemoryStream();stream.CopyTo(bytes);
            if(entry.FullName.EndsWith(".webp",StringComparison.OrdinalIgnoreCase))
                image=WebPArtwork.Decode(bytes.ToArray());
            else
            {
                bytes.Position=0; image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=bytes;image.DecodePixelWidth=1024;image.EndInit();image.Freeze();
            }
        }
        _artCache[file]=image;_artLru.AddLast(file);
        while(_artCache.Count>MaxCachedArt && _artLru.First is { } first)
        { _artCache.Remove(first.Value);_artLru.RemoveFirst(); }
        return image;
    }
    public int SynopsisCount=>Works.Count(work=>_backcovers.TryGetValue(work.Id,out var paragraphs)
        && paragraphs.Length>=2 && paragraphs.Take(2).All(p=>!string.IsNullOrWhiteSpace(p)));

    // Projection schema: ref, label, ancient, modern and English as emitted by
    // ReadBook. Bump this version whenever their extraction semantics change.
    // The global archive hash and assembly MVID are intentionally not part of
    // this key: unrelated edits must not invalidate an unchanged edition.
    private const string SearchProjectionVersion="hellenika-search-projection-v2";
    // Each repository owns one read-only archive. Shared bundles need one hash,
    // but different work IDs and overlay fingerprints must remain distinct.
    private readonly Dictionary<string,string> _editionFingerprints=new(StringComparer.Ordinal);
    internal int EditionFingerprintCount=>_editionFingerprints.Count;
    internal string SearchProjectionKey(WorkRecord work,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(!_editionFingerprints.TryGetValue(work.Bundle,out string? edition))
        {
            var entry=_archive.GetEntry("editions/"+work.Bundle+".json")
                ??throw new InvalidDataException("Missing edition: "+work.Bundle);
            using var stream=entry.Open();
            edition=App15DiskTextIndex.Fingerprint(stream,token);
            token.ThrowIfCancellationRequested();
            _editionFingerprints.Add(work.Bundle,edition);
        }
        token.ThrowIfCancellationRequested();
        string overlay=_translationDeltas.SearchProjectionFingerprint(work.Id);
        // JSON string tuple preserves exact boundaries even for unusual identifiers.
        return JsonSerializer.Serialize(new[]{SearchProjectionVersion,work.Id,work.Bundle,edition,overlay});
    }
    public BookDetail ReadBook(WorkRecord work)
    {
        using var doc=ReadJson("editions/"+work.Bundle+".json");var root=doc.RootElement;
        var greek=new Dictionary<string,string>();var english=new Dictionary<string,string>();
        var englishSources=new Dictionary<string,string>();
        var englishNotes=new Dictionary<string,string>();
        var greekDrafts=new HashSet<string>();var englishDrafts=new HashSet<string>();
        if(root.TryGetProperty("directGreek",out var direct) && direct.TryGetProperty("sections",out var elSections))
        {
            foreach(var p in elSections.EnumerateObject())
                if(p.Value.ValueKind==JsonValueKind.Array&&p.Value.EnumerateArray().Any(IsDraft))greekDrafts.Add(p.Name);
            foreach(var p in elSections.EnumerateObject())
                greek[p.Name]=p.Value.ValueKind==JsonValueKind.Array?string.Join("\n\n",p.Value.EnumerateArray().Select(x=>GetString(x,"text")??"")):"";
        }
        if(root.TryGetProperty("views",out var views)&&views.TryGetProperty("en",out var enViews))
        {
            foreach(var row in enViews.EnumerateArray())
            {
                var key=GetString(row,"ref")??"";
                english[key]=GetString(row,"en")??"";
                englishSources[key]=GetString(row,"source")??"";
                if(GetString(row,"editorial_note") is {} note)englishNotes[key]=note;
                if(IsDraft(row))englishDrafts.Add(key);
            }
        }
        _translationDeltas.AddTo(work.Id,greek,greekDrafts);
        _translationDeltas.AddEnglishTo(work.Id,english,englishSources,englishDrafts,englishNotes);
        _translationDeltas.ApplyBaseTo(work.Id,greek,english,greekDrafts,englishDrafts,englishSources,englishNotes);
        var sections=new List<ReadingSection>();
        foreach(var sec in root.GetProperty("sections").EnumerateArray())
        {
            string reference=GetString(sec,"ref")??"";
            sections.Add(new ReadingSection {
                Ref=reference, Label=GetString(sec,"label")??reference,
                Ancient=_translationDeltas.AncientFor(work.Id,reference,GetString(sec,"grc")??""),
                Modern=greek.GetValueOrDefault(reference)??"",
                English=english.GetValueOrDefault(reference)??GetString(sec,"en")??"",
                EnglishSource=englishSources.GetValueOrDefault(reference)??"",
                Explanation=string.Join("\n\n",new[]{NoteText(sec),_sectionEditorialNotes.GetValueOrDefault((work.Id,reference))??englishNotes.GetValueOrDefault(reference)??""}.Where(x=>!string.IsNullOrWhiteSpace(x))),
                SourceRecoveryNote=_translationDeltas.RecoveryNoteFor(work.Id,reference),
                ModernDraft=greekDrafts.Contains(reference),
                EnglishDraft=englishDrafts.Contains(reference)
            });
        }
        var editorial=root.TryGetProperty("editorialNote",out var notes)?GetString(notes,"el")??"":"";
        return new BookDetail { Sections=sections, BackcoverParagraphs=_backcovers.GetValueOrDefault(work.Id)??[], EditorialNote=editorial, Sources=Credits(root).Concat(_translationDeltas.EnglishCreditsFor(work.Id)).Distinct().ToArray() };
    }
    private static bool IsDraft(JsonElement row)=>
        GetString(row,"status")?.Contains("DRAFT",StringComparison.OrdinalIgnoreCase)==true||
        (row.ValueKind==JsonValueKind.Object&&row.TryGetProperty("requires_philological_review",out var review)&&review.ValueKind==JsonValueKind.True);
    private static List<SourceCredit> Credits(JsonElement root)
    {
        var list=new List<SourceCredit>();
        void Add(string language,string role,JsonElement entry)
        {
            if(entry.ValueKind!=JsonValueKind.Object)return;
            string Value(string name)=>GetString(entry,name)??"";
            var credit=new SourceCredit(language,role,Value("label"),Value("license"),Value("url"),Value("licenseUrl"),Value("credit"));
            if((credit.Label+credit.License+credit.Url+credit.Credit).Length>0)list.Add(credit);
        }
        if(root.TryGetProperty("original",out var original))Add("grc","Αρχαίο κείμενο",original);
        if(root.TryGetProperty("translations",out var translations)&&translations.ValueKind==JsonValueKind.Object)
        {
            if(translations.TryGetProperty("el",out var modern))Add("el","Νεοελληνική απόδοση",modern);
            if(translations.TryGetProperty("en",out var english))Add("en","English translation",english);
        }
        return list;
    }
    private static string NoteText(JsonElement section)
    {
        var notes=new List<string>();
        foreach(var name in new[]{"notes","note","credit"})
        {
            if(!section.TryGetProperty(name,out var value))continue;
            if(value.ValueKind==JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()))
                notes.Add(value.GetString()!);
            else if(value.ValueKind==JsonValueKind.Array)
            {
                foreach(var line in value.EnumerateArray()) if(line.ValueKind==JsonValueKind.String && !string.IsNullOrWhiteSpace(line.GetString()))notes.Add(line.GetString()!);
            }
        }
        return string.Join("\n\n",notes);
    }
    public void Dispose()=>_archive.Dispose();
}