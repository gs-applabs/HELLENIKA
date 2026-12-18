using System.IO;
using System.Text.Json;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Documented consultation bibliography, kept distinct from active-text licences.</summary>
internal static class SourceBibliography
{
    private static readonly Lazy<Dictionary<string,SourceCredit[]>> Entries = new(Load);
    internal static IReadOnlyList<SourceCredit> For(string work) =>
        Entries.Value.TryGetValue(work,out var rows) ? rows : Array.Empty<SourceCredit>();

    internal static int WorkCount => Entries.Value.Count;
    internal static int ReferenceCount => Entries.Value.Values.Sum(rows=>rows.Length);
    internal static bool IsWebAddress(string value) =>
        Uri.TryCreate(value,UriKind.Absolute,out var uri) &&
        (uri.Scheme=="https"||uri.Scheme=="http") && !string.IsNullOrWhiteSpace(uri.Host)
        && string.IsNullOrEmpty(uri.UserInfo);

    private static Dictionary<string,SourceCredit[]> Load()
    {
        using var stream=typeof(SourceBibliography).Assembly.GetManifestResourceStream("Hellenika.SourceBibliography")
            ?? throw new InvalidDataException("Missing work source bibliography");
        using var doc=JsonDocument.Parse(stream);
        var root=doc.RootElement;
        if(root.GetProperty("format").GetString()!="HELLENIKA work bibliography v1")
            throw new InvalidDataException("Invalid work source bibliography");
        var rows=new Dictionary<string,List<SourceCredit>>(StringComparer.Ordinal);
        string S(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
        var seen=new HashSet<(string Work,string Url)>();
        foreach(var entry in root.GetProperty("entries").EnumerateArray())
        {
            string work=S(entry,"work_id"),url=S(entry,"url");
            if(string.IsNullOrWhiteSpace(work)||!IsWebAddress(url)||!seen.Add((work,url)))
                throw new InvalidDataException("Invalid/duplicate bibliography record");
            if(!rows.TryGetValue(work,out var list)) rows.Add(work,list=new List<SourceCredit>());
            var refs=entry.GetProperty("refs").EnumerateArray().Select(v=>v.GetString()??"").Where(v=>v.Length>0).ToArray();
            string scope=refs.Length==0?"":"Χωρία: "+string.Join(", ",refs);
            string role=S(entry,"kind") switch {
                "critical_edition"=>"Κριτική έκδοση — διασταύρωση",
                "critical_commentary"=>"Κριτικό υπόμνημα — διασταύρωση",
                "lexicon"=>"Λεξικογραφική μαρτυρία",
                "earlier_digital_witness" or "digital_witness"=>"Ψηφιακός μάρτυρας — διασταύρωση",
                _=>"Βιβλιογραφία / ιστορική τεκμηρίωση"
            };
            var records=entry.GetProperty("records").EnumerateArray().Select(v=>v.GetString()??"").Where(v=>v.Length>0).ToArray();
            string detail=string.Join("\n",new[]{S(entry,"credit"),scope,records.Length>0?"Μητρώα τεκμηρίωσης: "+records.Length:"",
                "Αναφορά μελέτης· δεν δηλώνει από μόνη της χρήση ως ενεργό κείμενο ή άδεια αναδημοσίευσης."}.Where(x=>x.Length>0));
            list.Add(new SourceCredit("grc",role,S(entry,"label"),S(entry,"license"),url,S(entry,"license_url"),detail));
        }
        return rows.ToDictionary(p=>p.Key,p=>p.Value.ToArray(),StringComparer.Ordinal);
    }
}
