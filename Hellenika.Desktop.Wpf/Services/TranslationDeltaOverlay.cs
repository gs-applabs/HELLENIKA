using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Verified, embedded translations on top of the immutable production corpus.
/// No network, disk cache, or rewriting of user data. Fixture libraries never receive real deltas.</summary>
internal sealed class TranslationDeltaOverlay
{
    private const string Prefix = "Hellenika.Translations.";
    private readonly Dictionary<string, Dictionary<string, string>> _texts = new(StringComparer.Ordinal);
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
        result.Pass = last;
        return result;
    }

    private void ApplyEditorialCorrections(string corpusHash,
        Dictionary<(string Work,string Ref), (string Label,string Hash,int Pass,string Blob)> bindings)
    {
        const string prefix = Prefix + "Corrections.";
        var pending = new Dictionary<(string Work,string Ref),string>();
        foreach (var name in typeof(TranslationDeltaOverlay).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix,StringComparison.Ordinal) && n.EndsWith(".json",StringComparison.Ordinal))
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
