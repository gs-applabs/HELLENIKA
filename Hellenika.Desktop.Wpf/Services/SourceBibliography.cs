using System.IO;
using System.Text.Json;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Documented consultation bibliography, kept distinct from active-text licences.
/// Only exact recorded work/ref identifiers are matched; a missing scope is not a passage match.</summary>
internal static class SourceBibliography
{
    internal sealed record Reference(string WorkId,SourceCredit Credit,string[] Refs,string Record)
    {
        internal bool Covers(string reference)=>Refs.Contains(reference,StringComparer.Ordinal);
        internal string Scope=>Refs.Length==0?"Δεν έχει δηλωθεί συγκεκριμένο χωρίο":"Χωρία: "+string.Join(", ",Refs);
        public string Caption=>Credit.Role+" · "+Credit.Label;
        internal string Detail=>Credit.Text+"\n"+Scope+"\nΜητρώο: "+Record+
            "\nΑναφορά μελέτης· δεν πιστοποιεί ανεξάρτητο μάρτυρα, φιλολογικό έλεγχο ή δικαίωμα αναδημοσίευσης.";
    }

    private const string SeedPrefix="Hellenika.Bibliography.Seed.";
    private static readonly Lazy<Dictionary<string,Reference[]>> Entries=new(Load);
    internal static IReadOnlyList<Reference> ReferencesFor(string work)=>
        Entries.Value.TryGetValue(work,out var rows)?rows:Array.Empty<Reference>();
    internal static IReadOnlyList<SourceCredit> For(string work)=>ReferencesFor(work).Select(r=>r.Credit).Distinct().ToArray();
    internal static int WorkCount=>Entries.Value.Count;
    internal static int ReferenceCount=>Entries.Value.Values.Sum(rows=>rows.Length);
    internal static IEnumerable<string> ReferencedWorkIds=>Entries.Value.Keys.OrderBy(id=>id,StringComparer.Ordinal);
    internal static bool IsWebAddress(string value)=>
        Uri.TryCreate(value,UriKind.Absolute,out var uri) &&
        (uri.Scheme=="https"||uri.Scheme=="http") && !string.IsNullOrWhiteSpace(uri.Host)
        && string.IsNullOrEmpty(uri.UserInfo);

    internal static Reference[] Parse(Stream stream,string record)
    {
        using var doc=JsonDocument.Parse(stream);
        var root=doc.RootElement;
        string S(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
        string[] A(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Array
            ?v.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()??"").Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToArray():[];
        string format=S(root,"format");
        if(format!="HELLENIKA bibliography seed v1"&&format!="HELLENIKA work bibliography v1")
            throw new InvalidDataException("Invalid work source bibliography: "+record);
        var rows=new List<Reference>();
        foreach(var entry in root.GetProperty("entries").EnumerateArray())
        {
            string work=S(entry,"work_id"),url=S(entry,"url");
            if(string.IsNullOrWhiteSpace(work)||!IsWebAddress(url))
                throw new InvalidDataException("Invalid bibliography record: "+record);
            var refs=A(entry,"refs");
            string role=S(entry,"kind") switch
            {
                "critical_edition"=>"Κριτική έκδοση — διασταύρωση",
                "critical_commentary"=>"Κριτικό υπόμνημα — διασταύρωση",
                "lexicon"=>"Λεξικογραφική μαρτυρία",
                "earlier_digital_witness" or "digital_witness"=>"Ψηφιακή μαρτυρία — αναφορά",
                "manuscript_catalogue"=>"Κατάλογος χειρογράφων",
                _=>"Βιβλιογραφία / τεκμηρίωση"
            };
            var records=A(entry,"records");
            string origin=records.Length>0?string.Join("\n",records):record;
            string label=S(entry,"label");
            var credit=new SourceCredit("grc",role,label.Length>0?label:url,S(entry,"license"),url,S(entry,"license_url"),S(entry,"credit"));
            rows.Add(new(work,credit,refs,origin));
        }
        return rows.ToArray();
    }

    private static Dictionary<string,Reference[]> Load()
    {
        var assembly=typeof(SourceBibliography).Assembly;
        var rows=new List<Reference>();
        // Reuse the curated seed files shipped by this exact reader revision.
        // The separate repository-wide generator remains the full audit owner.
        var resources=assembly.GetManifestResourceNames().Where(n=>n.StartsWith(SeedPrefix,StringComparison.Ordinal)).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
        foreach(var name in resources)
        {
            using var stream=assembly.GetManifestResourceStream(name)??throw new InvalidDataException("Missing bibliography seed: "+name);
            rows.AddRange(Parse(stream,"data/source-bibliography/"+name[SeedPrefix.Length..]));
        }
        return rows.GroupBy(r=>r.WorkId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.Ordinal);
    }

    internal const string EditionAppendixHeading="ΒΙΒΛΙΟΓΡΑΦΙΚΕΣ ΑΝΑΦΟΡΕΣ ΧΩΡΙΩΝ";
    internal const string EditionAppendixNotice="Καταγεγραμμένες αναφορές μελέτης· όχι ενεργές πηγές, άδεια αναδημοσίευσης ή πιστοποίηση ανεξάρτητης αντιπαραβολής.";
    internal static string[] EditionAppendix(string work,IEnumerable<ReadingSection> exported)=>
        EditionAppendix(work,exported,ReferencesFor(work));

    // Unscoped references must not be assigned to an exported passage.
    internal static string[] EditionAppendix(string work,IEnumerable<ReadingSection> exported,IEnumerable<Reference> references)
    {
        var order=exported.Select(s=>s.Ref).Where(r=>!string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.Ordinal).ToArray();
        if(order.Length==0)return [];
        var result=new List<string>();
        foreach(var group in references.Where(r=>r.WorkId==work).GroupBy(r=>r.Credit))
        {
            var known=group.SelectMany(r=>r.Refs).ToHashSet(StringComparer.Ordinal);
            var matched=order.Where(known.Contains).ToArray();
            if(matched.Length==0)continue;
            var matching=matched.ToHashSet(StringComparer.Ordinal);
            var records=group.Where(r=>r.Refs.Any(matching.Contains)).Select(r=>r.Record).Distinct(StringComparer.Ordinal);
            result.Add(group.Key.Text+"\nHELLENIKA: "+work+" / "+string.Join(", ",matched)+
                "\nΜητρώα: "+string.Join("; ",records));
        }
        return result.Count==0?[]:[EditionAppendixNotice,..result];
    }

    internal static string PassageCitation(WorkRecord work,ReadingSection section)=>
        $"{work.AuthorName}, {work.Title}, {section.Label} (HELLENIKA: {work.Id} / {section.Ref})";

    internal static string TranslationStatus(ReadingSection section)=>
        "Αρχαία: "+(string.IsNullOrWhiteSpace(section.Ancient)?"μη διαθέσιμο":section.HasRecoveredSource?
            "αποκατεστημένη ανάγνωση — εκκρεμεί ανεξάρτητος φιλολογικός έλεγχος":"διαθέσιμο")+
        "\nΝέα ελληνικά: "+Status(section.Modern,section.ModernDraft)+
        "\nEnglish: "+Status(section.English,section.EnglishDraft)+
        (string.IsNullOrWhiteSpace(section.EnglishSource)?"":"\nΔηλωμένη αγγλική προέλευση: "+section.EnglishSource);

    private static string Status(string text,bool draft)=>string.IsNullOrWhiteSpace(text)?"μη διαθέσιμο":
        draft?"πρόχειρη μετάφραση — χωρίς φιλολογικό έλεγχο":"διαθέσιμη — χωρίς ένδειξη πρόχειρης απόδοσης (όχι νέα πιστοποίηση)";
}
