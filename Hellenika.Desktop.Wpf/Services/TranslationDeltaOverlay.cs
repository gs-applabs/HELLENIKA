using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Verified, embedded translations on top of the immutable production corpus.
/// No network, disk cache, or rewriting of user data. Fixture libraries never receive real deltas.</summary>
internal sealed class TranslationDeltaOverlay
{
    private const string Prefix = "Hellenika.Translations.";
    private readonly Dictionary<string, Dictionary<string, string>> _texts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, (string Text,string Source,string Note)>> _english = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Work,string Ref), (string Old,string Revised)> _baseGreek = new();
    private readonly Dictionary<(string Work,string Ref), (string Old,string Revised,bool View,SourceCredit? Credit,string Note)> _baseEnglish = new();
    private readonly Dictionary<string, HashSet<SourceCredit>> _englishCredits = new(StringComparer.Ordinal);
    public IReadOnlyList<SourceCredit> EnglishCreditsFor(string work) => _englishCredits.TryGetValue(work, out var credits)
        ? credits.OrderBy(c => c.Url,StringComparer.Ordinal).ToArray() : Array.Empty<SourceCredit>();
    public int EnglishCount => _english.Values.Sum(rows => rows.Count);
    public int EnglishCountFor(string work) => _english.TryGetValue(work, out var rows) ? rows.Count : 0;
    private readonly Dictionary<(string Work,string Ref), (string Text,string Note)> _recoveredSource = new();
    public string AncientFor(string work,string reference,string original) =>
        _recoveredSource.TryGetValue((work,reference),out var value) ? value.Text : original;
    public string RecoveryNoteFor(string work,string reference) =>
        _recoveredSource.TryGetValue((work,reference),out var value) ? value.Note : "";
    private readonly Dictionary<string,(string Title,string English)> _workTitles = new(StringComparer.Ordinal);
    public string TitleFor(string work,string original) =>
        _workTitles.TryGetValue(work,out var value) ? value.Title : original;
    public string? EnglishTitleFor(string work,string? original) =>
        _workTitles.TryGetValue(work,out var value) ? value.English : original;
    public int Pass { get; private set; }
    public int Count { get; private set; }
    public int CorrectedCount { get; private set; }
    public int CountFor(string work) => _texts.TryGetValue(work, out var rows) ? rows.Count : 0;

    private static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidDataException("Translation delta: " + error);
    }
    private static string S(JsonElement e, string k) => e.GetProperty(k).GetString() ?? throw new InvalidDataException("Missing " + k);
    private static int N(JsonElement e, string k) => e.GetProperty(k).GetInt32();
    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
    private static string Sha(string value) => Hex(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static int Characters(string value)
    {
        int n = 0;
        foreach (var rune in value.EnumerateRunes()) n++;
        return n;
    }
    private static byte[] Resource(string name)
    {
        using var stream = typeof(TranslationDeltaOverlay).Assembly.GetManifestResourceStream(Prefix + name)
            ?? throw new InvalidDataException("Missing embedded translation resource: " + name);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
    private static string GitBlob(byte[] bytes)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.ASCII.GetBytes("blob " + bytes.Length.ToString(CultureInfo.InvariantCulture) + "\0"));
        hash.AppendData(bytes);
        return Hex(hash.GetHashAndReset());
    }
    private static int Coverage(JsonElement work, string language, string field)
        => N(work.GetProperty("translationCoverage").GetProperty(language), field);

    public static TranslationDeltaOverlay Load(ZipArchive archive, JsonElement catalog)
    {
        var result = new TranslationDeltaOverlay();
        var works = catalog.GetProperty("works").EnumerateArray().ToDictionary(w => S(w,"id"), StringComparer.Ordinal);
        // Keep the existing explicitly synthetic CI fixture isolated from production texts.
        if (works.Count > 0 && works.Keys.All(id => id.StartsWith("ci-", StringComparison.Ordinal)))
            return result;
        using var indexDoc = JsonDocument.Parse(Resource("index.json"));
        var index = indexDoc.RootElement;
        Require(S(index,"format") == "HELLENIKA translation delta index v1", "unknown index format");
        int last = N(index,"base_pass");
        var expected = index.GetProperty("effective_counts");
        var source = new Dictionary<string, (string Label, string Text)>(StringComparer.Ordinal);
        var existing = new HashSet<string>(StringComparer.Ordinal);
        var validated = new Dictionary<(string Work,string Ref), string>();
        var bindings = new Dictionary<(string Work,string Ref), (string Label, string Hash, int Pass, string Blob)>();
        string loadedWork = "";
        foreach (var item in index.GetProperty("deltas").EnumerateArray())
        {
            int pass = N(item,"pass");
            Require(pass == last + 1, "non-contiguous pass sequence");
            string file = "P" + pass.ToString(CultureInfo.InvariantCulture) + ".json";
            Require(S(item,"path") == "data/translation-deltas/" + file, "invalid delta path");
            byte[] raw = Resource(file);
            Require(GitBlob(raw) == S(item,"git_blob"), "Git blob mismatch: " + file);
            using var deltaDoc = JsonDocument.Parse(raw);
            var delta = deltaDoc.RootElement;
            Require(S(delta,"format") == "HELLENIKA translation delta v1" && N(delta,"pass") == pass
                && N(delta,"base_pass") == N(index,"base_pass")
                && S(delta,"base_master_sha256") == S(index,"base_master_sha256")
                && S(delta,"source_corpus_sha256") == S(index,"base_corpus_sha256")
                && S(delta,"base_commit") == S(index,"base_commit")
                && S(delta,"language") == "el" && S(delta,"status") == "TRANSLATED_DRAFT_UNREVIEWED",
                "wrong base, language or status: " + file);
            string wid = S(delta,"work_id");
            Require(wid == S(item,"work_id") && works.ContainsKey(wid), "unknown work: " + wid);
            var work = works[wid];
            string edition = "editions/" + S(work,"bundle") + ".json";
            Require(edition == S(delta,"edition_file"), "edition identity mismatch");
            if (loadedWork != wid)
            {
                var member = archive.GetEntry(edition) ?? throw new InvalidDataException("Missing edition: " + edition);
                using var stream = member.Open();
                using var doc = JsonDocument.Parse(stream);
                var root = doc.RootElement;
                source = root.GetProperty("sections").EnumerateArray().ToDictionary(
                    s => S(s,"ref"), s => (S(s,"label"),S(s,"grc")), StringComparer.Ordinal);
                existing = new HashSet<string>(StringComparer.Ordinal);
                if (root.TryGetProperty("directGreek",out var direct) && direct.TryGetProperty("sections",out var sections))
                    foreach (var prop in sections.EnumerateObject()) existing.Add(prop.Name);
                Require(existing.Count == Coverage(work,"el","translated") && source.Count == Coverage(work,"el","total"),
                    "base coverage mismatch: " + wid);
                loadedWork = wid;
            }
            if (!result._texts.TryGetValue(wid,out var texts))
                result._texts.Add(wid,texts = new Dictionary<string,string>(StringComparer.Ordinal));
            var entries = delta.GetProperty("entries");
            var refs = item.GetProperty("refs").EnumerateArray().Select(x => x.GetString()).ToArray();
            Require(entries.GetArrayLength() == N(item,"new_el") && refs.Length == entries.GetArrayLength(), "entry count mismatch");
            int offset = 0;
            foreach (var entry in entries.EnumerateArray())
            {
                string reference = S(entry,"ref");
                Require(reference == refs[offset++] && source.ContainsKey(reference), "unmatched ref: " + reference);
                Require(!existing.Contains(reference) && !texts.ContainsKey(reference), "ref already translated: " + wid + ":" + reference);
                var original = source[reference];
                string fingerprint = S(entry,"source_grc_sha256");
                Require(original.Label == S(entry,"label") && Characters(original.Text) == N(entry,"grc_characters")
                    && Sha(original.Text) == fingerprint, "original mismatch: " + wid + ":" + reference);
                string translation = S(entry,"modern_greek");
                Require(!string.IsNullOrWhiteSpace(translation) && entry.GetProperty("requires_philological_review").GetBoolean(), "invalid draft");
                if (entry.TryGetProperty("reused_exact_source_ref",out var reuse))
                {
                    string prior = reuse.GetString() ?? "";
                    Require(validated.TryGetValue((wid,prior),out var priorHash) && priorHash == fingerprint
                        && texts.TryGetValue(prior,out var priorText) && priorText == translation, "invalid exact-source reuse");
                }
                texts.Add(reference,translation);
                validated.Add((wid,reference),fingerprint);
                bindings.Add((wid,reference),(original.Label,fingerprint,pass,S(item,"git_blob")));
                result.Count++;
            }
            last = pass;
        }
        foreach (var pair in result._texts)
        {
            var work = works[pair.Key];
            Require(Coverage(work,"el","translated") + pair.Value.Count <= Coverage(work,"el","total"), "coverage overflow");
        }
        Require(works.Values.Sum(w => Coverage(w,"el","translated")) + result.Count == N(expected,"el")
            && works.Values.Sum(w => Coverage(w,"en","translated")) == N(expected,"en")
            && works.Values.Where(w => S(w,"author") == "hgw").Sum(w => Coverage(w,"el","translated")) + result._texts.Where(pair => S(works[pair.Key],"author") == "hgw").Sum(pair => pair.Value.Count) == N(expected,"aristotle_el")
            && works.Values.Where(w => S(w,"author") == "hgw").Sum(w => Coverage(w,"en","translated")) == N(expected,"aristotle_en")
            && works.Values.Where(w => S(w,"author") == "hgw").Sum(w => Coverage(w,"el","total")) == N(expected,"aristotle_total"),
            "catalogue effective totals mismatch");
        result.ApplyEditorialCorrections(S(index,"base_corpus_sha256"),bindings);
        result.LoadEnglish(archive,works,S(index,"base_corpus_sha256"));
        result.LoadBaseCorrections(archive,works,S(index,"base_corpus_sha256"));
        result.LoadSourceRecovery(archive,works,S(index,"base_corpus_sha256"));
        result.LoadWorkTitles(index,works,bindings);
        result.Pass = last;
        return result;
    }

    private void LoadWorkTitles(JsonElement index, Dictionary<string,JsonElement> works,
        Dictionary<(string Work,string Ref),(string Label,string Hash,int Pass,string Blob)> bindings)
    {
        if (!index.TryGetProperty("work_title_corrections",out var corrections)) return;
        foreach (var correction in corrections.EnumerateArray())
        {
            string wid = S(correction,"work_id");
            Require(works.ContainsKey(wid) && !_workTitles.ContainsKey(wid),"duplicate or unknown title correction");
            var work = works[wid];
            Require(S(work,"bundle") == S(correction,"bundle") &&
                S(work,"title") == S(correction,"original_title"),"stale title correction");
            string title = S(correction,"revised_title"), english = S(correction,"revised_english_title");
            Require(!string.IsNullOrWhiteSpace(title) && title != S(work,"title") &&
                !string.IsNullOrWhiteSpace(english),"invalid corrected title");
            var anchors = correction.GetProperty("source_refs");
            var refs = new HashSet<string>(StringComparer.Ordinal);
            Require(anchors.GetArrayLength() > 0 && anchors.GetArrayLength() == Coverage(work,"el","total"),
                "incomplete title correction anchors");
            foreach (var anchor in anchors.EnumerateArray())
            {
                string reference = S(anchor,"ref");
                Require(refs.Add(reference) && bindings.TryGetValue((wid,reference),out var binding)
                    && binding.Label == S(anchor,"label") && binding.Hash == S(anchor,"source_grc_sha256"),
                    "title correction source mismatch");
            }
            var evidence = correction.GetProperty("source_references");
            Require(evidence.GetArrayLength() > 0 && evidence.EnumerateArray().All(
                url => (url.GetString() ?? "").StartsWith("https://",StringComparison.Ordinal)),
                "missing title correction evidence");
            _workTitles.Add(wid,(title,english));
        }
    }

    private void LoadSourceRecovery(ZipArchive archive, Dictionary<string,JsonElement> works,string baseHash)
    {
        const string prefix = Prefix + "SourceRecovery.";
        foreach (var name in typeof(TranslationDeltaOverlay).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix,StringComparison.Ordinal)).OrderBy(n => n,StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(Resource(name.Substring(Prefix.Length)));
            var root = doc.RootElement;
            Require(S(root,"format") == "HELLENIKA source recovery overlay v1"
                && S(root,"status") == "AI_COLLATED_DRAFT_INDEPENDENT_REVIEW_PENDING"
                && S(root,"base_corpus_sha256") == baseHash,"invalid source recovery document");
            foreach (var entry in root.GetProperty("entries").EnumerateArray())
            {
                string wid=S(entry,"work_id"), reference=S(entry,"ref");
                Require(works.ContainsKey(wid),"unknown recovered source work");
                var key=(wid,reference);
                Require(!_recoveredSource.ContainsKey(key),"duplicate recovered source");
                var member=archive.GetEntry("editions/"+S(works[wid],"bundle")+".json")
                    ?? throw new InvalidDataException("Missing recovery edition");
                using var stream=member.Open();
                using var ed=JsonDocument.Parse(stream);
                var original=ed.RootElement.GetProperty("sections").EnumerateArray()
                    .Single(s=>S(s,"ref")==reference);
                string text=S(original,"grc"), restored=S(entry,"restored_grc"), url=S(entry,"source_url");
                Require(S(original,"label")==S(entry,"label") && text==S(entry,"original_grc")
                    && Sha(text)==S(entry,"source_grc_sha256"),"recovery source anchor mismatch");
                Require(!string.IsNullOrWhiteSpace(restored) && restored!=text
                    && url.StartsWith("https://",StringComparison.Ordinal)
                    && entry.GetProperty("requires_philological_review").GetBoolean()
                    && _texts.TryGetValue(wid,out var el) && el.ContainsKey(reference)
                    && _english.TryGetValue(wid,out var en) && en.ContainsKey(reference),
                    "recovery requires aligned Greek and English drafts");
                _recoveredSource.Add(key,(restored,S(entry,"editorial_note")+"\nΑρχική ανάγνωση / Original reading: "+text+"\n"+url));
            }
        }
    }

    private void ApplyEditorialCorrections(string corpusHash,
        Dictionary<(string Work,string Ref), (string Label,string Hash,int Pass,string Blob)> bindings)
    {
        const string prefix = Prefix + "Corrections.";
        var pending = new Dictionary<(string Work,string Ref),string>();
        foreach (var name in typeof(TranslationDeltaOverlay).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix,StringComparison.Ordinal) && n.EndsWith(".json",StringComparison.Ordinal) && !n.EndsWith("-base.json",StringComparison.Ordinal))
            .OrderBy(n => n,StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(Resource(name.Substring(Prefix.Length)));
            var root = doc.RootElement;
            Require(S(root,"format") == "HELLENIKA editorial correction overlay v1"
                && S(root,"status") == "AI_REVIEWED_DRAFT" && S(root,"base_corpus_sha256") == corpusHash,
                "invalid editorial correction base or format");
            foreach (var entry in root.GetProperty("entries").EnumerateArray())
            {
                var key = (Work:S(entry,"work_id"), Ref:S(entry,"ref"));
                Require(bindings.TryGetValue(key,out var anchor), "editorial target is not an indexed draft");
                Require(anchor.Label == S(entry,"label") && anchor.Hash == S(entry,"source_grc_sha256")
                    && anchor.Pass == N(entry,"delta_pass") && anchor.Blob == S(entry,"delta_git_blob"),
                    "editorial source or delta mismatch: " + key);
                string original = S(entry,"original_el"), revised = S(entry,"revised_el");
                Require(_texts[key.Work][key.Ref] == original && !string.IsNullOrWhiteSpace(revised)
                    && revised != original && pending.TryAdd(key,revised), "invalid or overlapping editorial correction: " + key);
            }
        }
        foreach (var pair in pending) _texts[pair.Key.Work][pair.Key.Ref] = pair.Value;
        CorrectedCount = pending.Count;
    }


    internal static SourceCredit? HistoricalEnglishCredit(JsonElement entry)
    {
        if (!entry.TryGetProperty("source_provenance", out var p)) return null;
        Require(p.ValueKind == JsonValueKind.Object && p.TryGetProperty("kind",out var kind)
            && kind.ValueKind == JsonValueKind.String && kind.GetString() == "historical_translation",
            "unknown English provenance");
        foreach (var key in new[] {"translator","credit","source_url","source_blob","source_card","license","license_url","alignment"})
            Require(p.TryGetProperty(key,out var value) && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()), "missing or invalid English provenance: " + key);
        string blob = S(p,"source_blob");
        Require(blob.Length == 40 && blob.All(c => "0123456789abcdef".Contains(c)), "invalid historical English blob");
        string url = S(p,"source_url"), licenseUrl = S(p,"license_url");
        Require(url.StartsWith("https://",StringComparison.Ordinal) && licenseUrl.StartsWith("https://",StringComparison.Ordinal),
            "invalid historical English provenance URL");
        return new SourceCredit("en", "Historical English translation (review pending)", S(p,"translator"),
            S(p,"license"), url, licenseUrl, S(p,"credit"));
    }

    private void LoadEnglish(ZipArchive archive, Dictionary<string,JsonElement> works, string baseHash)
    {
        using var doc = JsonDocument.Parse(Resource("English.index.json"));
        var index = doc.RootElement;
        Require(S(index,"format") == "HELLENIKA active English overlay index v1"
            && S(index,"status") == "ACTIVE_DRAFTS_INDEPENDENT_REVIEW_PENDING"
            && S(index,"base_corpus_sha256") == baseHash, "invalid English overlay index");
        foreach (var item in index.GetProperty("packages").EnumerateArray())
        {
            string file = S(item,"file");
            Require(Path.GetFileName(file) == file && file.EndsWith(".json",StringComparison.Ordinal), "invalid English package name");
            byte[] raw = Resource("English.Packages." + file);
            Require(GitBlob(raw) == S(item,"git_blob"), "English package blob mismatch");
            using var packDoc = JsonDocument.Parse(raw);
            var pack = packDoc.RootElement;
            Require(S(pack,"format") == "HELLENIKA English integration candidate v1"
                && S(pack,"status") == "AI_REVIEWED_DRAFT_NOT_RUNTIME_ACTIVATED"
                && S(pack,"base_corpus_sha256") == baseHash, "invalid English package base/status");
            int count = 0;
            foreach (var candidate in pack.GetProperty("works").EnumerateArray())
            {
                string wid = S(candidate,"work_id");
                Require(works.ContainsKey(wid) && !_english.ContainsKey(wid), "unknown or overlapping English work: " + wid);
                var work = works[wid];
                Require(S(work,"bundle") == S(candidate,"bundle"), "English bundle mismatch");
                var member = archive.GetEntry("editions/" + S(work,"bundle") + ".json") ?? throw new InvalidDataException("Missing English edition: " + wid);
                using var stream = member.Open();
                using var edition = JsonDocument.Parse(stream);
                var root = edition.RootElement;
                var source = root.GetProperty("sections").EnumerateArray().ToDictionary(s => S(s,"ref"),StringComparer.Ordinal);
                int total = Coverage(work,"en","total");
                Require(source.Count == total && total == N(candidate,"expected_total"), "English source count mismatch");
                var existing = new HashSet<string>(StringComparer.Ordinal);
                void Mark(JsonElement row)
                {
                    if (row.TryGetProperty("en",out var text) && text.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(text.GetString()))
                        existing.Add(S(row,"ref"));
                }
                foreach (var row in source.Values) Mark(row);
                if (root.TryGetProperty("views",out var views) && views.TryGetProperty("en",out var en))
                {
                    var viewRefs = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var row in en.EnumerateArray())
                    {
                        string reference = S(row,"ref");
                        Require(source.ContainsKey(reference) && viewRefs.Add(reference), "invalid base English view");
                        Mark(row);
                    }
                }
                Require(existing.Count == Coverage(work,"en","translated") && existing.Count == N(candidate,"expected_base_en"), "English base coverage mismatch");
                var rows = new Dictionary<string,(string Text,string Source,string Note)>(StringComparer.Ordinal);
                foreach (var entry in candidate.GetProperty("entries").EnumerateArray())
                {
                    string reference = S(entry,"ref");
                    Require(source.ContainsKey(reference) && !existing.Contains(reference) && !rows.ContainsKey(reference), "existing or duplicate English ref");
                    var original = source[reference];
                    Require(S(original,"label") == S(entry,"label") && Sha(S(original,"grc")) == S(entry,"source_grc_sha256"), "English source mismatch: " + wid + ":" + reference);
                    string translation = S(entry,"english");
                    Require(!string.IsNullOrWhiteSpace(translation) && (S(entry,"source_language") is "grc" or "la")
                        && entry.GetProperty("requires_philological_review").GetBoolean() && !entry.GetProperty("publication_ready").GetBoolean(), "invalid English draft");
                    var credit = HistoricalEnglishCredit(entry);
                    if (credit != null)
                    {
                        if (!_englishCredits.TryGetValue(wid,out var credits))
                            _englishCredits.Add(wid,credits = new HashSet<SourceCredit>());
                        credits.Add(credit);
                    }
                    rows.Add(reference,(translation,credit?.Text ?? ("HELLENIKA direct source translation " + S(pack,"pass")),S(entry,"editorial_note")));
                }
                Require(rows.Count > 0 && rows.Count + existing.Count <= total, "English coverage overflow");
                _english.Add(wid,rows);
                count += rows.Count;
            }
            Require(count == N(item,"new_en") && count == N(pack,"expected_new_en"), "English package count mismatch");
        }
        Require(EnglishCount == N(index,"expected_new_en"), "English overlay total mismatch");
    }

    private void LoadBaseCorrections(ZipArchive archive, Dictionary<string,JsonElement> works, string corpusHash)
    {
        const string prefix = Prefix + "Corrections.";
        var seen = new HashSet<(string Work,string Ref)>();
        // Reuse immutable source/English anchors across bulk recovered editions.
        var editionCache = new Dictionary<string, (JsonElement Edition, Dictionary<string, JsonElement> Source, Dictionary<string, JsonElement> English)>(StringComparer.Ordinal);
        foreach (var name in typeof(TranslationDeltaOverlay).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix,StringComparison.Ordinal) && n.EndsWith("-base.json",StringComparison.Ordinal))
            .OrderBy(n => n,StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(Resource(name.Substring(Prefix.Length)));
            var root = doc.RootElement;
            Require(S(root,"format") == "HELLENIKA base editorial correction v1" && S(root,"status") == "AI_REVIEWED_DRAFT"
                && S(root,"base_corpus_sha256") == corpusHash,"invalid base correction");
            foreach (var e in root.GetProperty("entries").EnumerateArray())
            {
                var key = (Work:S(e,"work_id"), Ref:S(e,"ref"));
                Require(seen.Add(key) && works.ContainsKey(key.Work),"duplicate or unknown base correction");
                if (!editionCache.TryGetValue(key.Work, out var cached))
                {
                    var member = archive.GetEntry("editions/" + S(works[key.Work],"bundle") + ".json") ?? throw new InvalidDataException("Missing edition");
                    using var stream = member.Open();
                    using var ed = JsonDocument.Parse(stream);
                    var rootEdition = ed.RootElement.Clone();
                    var sourceAnchors = rootEdition.GetProperty("sections").EnumerateArray()
                        .ToDictionary(s => S(s,"ref"), StringComparer.Ordinal);
                    var englishAnchors = rootEdition.TryGetProperty("views", out var allViews) && allViews.TryGetProperty("en", out var allEnglish)
                        ? allEnglish.EnumerateArray().ToDictionary(v => S(v,"ref"), StringComparer.Ordinal)
                        : new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                    cached = (rootEdition, sourceAnchors, englishAnchors);
                    editionCache.Add(key.Work, cached);
                }
                var edition = cached.Edition;
                Require(cached.Source.ContainsKey(key.Ref),"missing base editorial source");
                var src = cached.Source[key.Ref];
                Require(S(src,"label") == S(e,"label") && Sha(S(src,"grc")) == S(e,"source_grc_sha256"),"base editorial source mismatch");
                bool hasGreek = e.TryGetProperty("greek",out var g), hasEnglish = e.TryGetProperty("english",out var en);
                Require(hasGreek || hasEnglish,"empty base correction");
                if (hasGreek)
                {
                    Require(!_texts.TryGetValue(key.Work,out var added) || !added.ContainsKey(key.Ref),"Greek correction overlaps delta");
                    var existing = edition.GetProperty("directGreek").GetProperty("sections").GetProperty(key.Ref).EnumerateArray().ToArray();
                    var original = g.GetProperty("original_blocks").EnumerateArray().ToArray();
                    var revised = g.GetProperty("revised_blocks").EnumerateArray().ToArray();
                    Require(existing.Length > 0 && existing.Length == original.Length && existing.Length == revised.Length,"invalid Greek block count");
                    for (int i=0;i<existing.Length;i++)
                    {
                        Require(N(existing[i],"start")==N(original[i],"start") && N(existing[i],"end")==N(original[i],"end")
                            && S(existing[i],"text")==S(original[i],"text") && N(original[i],"start")==N(revised[i],"start")
                            && N(original[i],"end")==N(revised[i],"end") && !string.IsNullOrWhiteSpace(S(revised[i],"text")),"stale base Greek correction");
                    }
                    string oldText = string.Join("\n\n",original.Select(b=>S(b,"text")));
                    string newText = string.Join("\n\n",revised.Select(b=>S(b,"text")));
                    Require(oldText != newText && _baseGreek.TryAdd(key,(oldText,newText)),"invalid base Greek correction");
                }
                if (hasEnglish)
                {
                    Require(!_english.TryGetValue(key.Work,out var added) || !added.ContainsKey(key.Ref),"English correction overlaps overlay");
                    bool view = cached.English.TryGetValue(key.Ref,out var baseEnglish);
                    string oldText = S(view ? baseEnglish : src,"en"), newText = S(en,"revised");
                    var credit = HistoricalEnglishCredit(e);
                    Require(S(en,"origin")== (view ? "view" : "section") && oldText==S(en,"original") && !string.IsNullOrWhiteSpace(oldText)
                        && !string.IsNullOrWhiteSpace(newText) && oldText!=newText && _baseEnglish.TryAdd(key,(oldText,newText,view,credit,e.TryGetProperty("editorial_note",out var note) && note.ValueKind == JsonValueKind.String ? note.GetString() ?? "" : "")),"stale base English correction");
                    if (credit != null)
                    {
                        if (!_englishCredits.TryGetValue(key.Work,out var credits))
                            _englishCredits.Add(key.Work,credits = new HashSet<SourceCredit>());
                        credits.Add(credit);
                    }
                }
            }
        }
    }

    // Deterministic identity of the validated overlay inputs affecting this edition.
    // Include old anchors and view flags, not merely the latest global pass number.
    internal string SearchProjectionFingerprint(string work)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Field(string value)
        {
            var bytes=Encoding.UTF8.GetBytes(value);
            Span<byte> size=stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(size,bytes.Length);
            hash.AppendData(size);hash.AppendData(bytes);
        }
        Field("overlay-search-input-v2");Field(work);
        if(_texts.TryGetValue(work,out var greek))
            foreach(var row in greek.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {Field("el");Field(row.Key);Field(row.Value);}
        if(_english.TryGetValue(work,out var english))
            foreach(var row in english.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {Field("en");Field(row.Key);Field(row.Value.Text);Field(row.Value.Source);Field(row.Value.Note);}
        foreach(var row in _baseGreek.Where(p=>p.Key.Work==work).OrderBy(p=>p.Key.Ref,StringComparer.Ordinal))
        {Field("base-el");Field(row.Key.Ref);Field(row.Value.Old);Field(row.Value.Revised);}
        foreach(var row in _baseEnglish.Where(p=>p.Key.Work==work).OrderBy(p=>p.Key.Ref,StringComparer.Ordinal))
        {Field("base-en");Field(row.Key.Ref);Field(row.Value.Old);Field(row.Value.Revised);Field(row.Value.View?"view":"inline");Field(row.Value.Credit?.Text??"");Field(row.Value.Note);}
        foreach(var row in _recoveredSource.Where(p=>p.Key.Work==work).OrderBy(p=>p.Key.Ref,StringComparer.Ordinal))
        {Field("source-recovery");Field(row.Key.Ref);Field(row.Value.Text);Field(row.Value.Note);}
        if(_workTitles.TryGetValue(work,out var title))
        {Field("title-correction");Field(title.Title);Field(title.English);}
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    public void ApplyBaseTo(string work, Dictionary<string,string> greek, Dictionary<string,string> english,
        HashSet<string> greekDrafts, HashSet<string> englishDrafts,
        Dictionary<string,string>? englishSources = null, Dictionary<string,string>? englishNotes = null)
    {
        foreach (var row in _baseGreek.Where(p=>p.Key.Work==work))
        {
            Require(greek.TryGetValue(row.Key.Ref,out var old) && old==row.Value.Old,"base Greek reader anchor mismatch");
            greek[row.Key.Ref]=row.Value.Revised;
            greekDrafts.Add(row.Key.Ref);
        }
        foreach (var row in _baseEnglish.Where(p=>p.Key.Work==work))
        {
            bool exists=english.TryGetValue(row.Key.Ref,out var old);
            Require(row.Value.View ? exists && old==row.Value.Old : !exists,"base English reader anchor mismatch");
            english[row.Key.Ref]=row.Value.Revised;
            englishDrafts.Add(row.Key.Ref);
            if (row.Value.Credit is {} credit && englishSources != null)
                englishSources[row.Key.Ref] = credit.Text;
            if (englishNotes != null && !string.IsNullOrWhiteSpace(row.Value.Note))
                englishNotes[row.Key.Ref] = row.Value.Note;
        }
    }

    public void AddEnglishTo(string work, Dictionary<string,string> translations, Dictionary<string,string> sources, HashSet<string> drafts, Dictionary<string,string> notes)
    {
        if (!_english.TryGetValue(work,out var rows)) return;
        foreach (var row in rows)
        {
            Require(!translations.TryGetValue(row.Key,out var old) || string.IsNullOrWhiteSpace(old),"existing English changed");
            translations[row.Key] = row.Value.Text;
            sources[row.Key] = row.Value.Source;
            notes[row.Key] = row.Value.Note;
            drafts.Add(row.Key);
        }
    }

    public void AddTo(string work, Dictionary<string,string> translations, HashSet<string> drafts)
    {
        if (!_texts.TryGetValue(work,out var rows)) return;
        foreach (var row in rows)
        {
            Require(translations.TryAdd(row.Key,row.Value),"existing translation changed: " + work + ":" + row.Key);
            drafts.Add(row.Key);
        }
    }
}
