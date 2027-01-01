using System.IO;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Two editorial series and a separate review queue. Admission uses an
/// explicit author/work pair, never inference from language or author alone.</summary>
public static class CatalogueSeries
{
    public const string Ancient="Αρχαία Ελληνική Γραμματεία";
    public const string Medieval="Μεσαιωνική Ελληνική Γραμματεία";
    public const string Pending="Προς ιστορική εξακρίβωση";
    private sealed record Routes(HashSet<(string Author,string Work)> AncientWorks,
        HashSet<(string Author,string Work)> MedievalWorks);
    private static readonly Lazy<Routes> Known=new(Load);
    private static Routes Load()
    {
        using var stream=typeof(CatalogueSeries).Assembly.GetManifestResourceStream("Hellenika.CatalogueScope.Exclusions.json")
            ??throw new InvalidDataException("Missing historical series manifest.");
        using var doc=JsonDocument.Parse(stream);
        var root=doc.RootElement;
        if(root.GetProperty("schema").GetInt32()!=1||
           root.GetProperty("policy").GetString()!="ANCIENT_GREEK_LITERATURE_ONLY"||
           root.GetProperty("target_series").GetString()!=Medieval)
            throw new InvalidDataException("Invalid historical series manifest.");
        var ancient=new HashSet<(string,string)>();
        var medieval=new HashSet<(string,string)>();
        var authors=new HashSet<string>(StringComparer.Ordinal);
        var workIds=new HashSet<string>(StringComparer.Ordinal);
        void Add(HashSet<(string,string)> target,string author,string? id)
        {
            if(string.IsNullOrWhiteSpace(id)||!workIds.Add(id)||!target.Add((author,id)))
                throw new InvalidDataException("Duplicate or empty classified work ID.");
        }
        foreach(var entry in root.GetProperty("excluded_authors").EnumerateArray())
        {
            string? author=entry.GetProperty("author_id").GetString();
            if(string.IsNullOrWhiteSpace(author)||!authors.Add(author))
                throw new InvalidDataException("Duplicate or empty historical author ID.");
            foreach(var work in entry.GetProperty("work_ids").EnumerateArray())
                Add(medieval,author,work.GetString());
        }
        foreach(var entry in root.GetProperty("verified_ancient_authors").EnumerateArray())
        {
            string? author=entry.GetProperty("author_id").GetString();
            if(string.IsNullOrWhiteSpace(author)||!authors.Add(author))
                throw new InvalidDataException("Duplicate or conflicting historical author ID.");
            var inventory=entry.GetProperty("catalogue_work_ids").EnumerateArray()
                .Select(x=>x.GetString()).ToHashSet(StringComparer.Ordinal);
            foreach(var work in entry.GetProperty("verified_ancient_works").EnumerateArray())
            {
                string? id=work.GetProperty("work_id").GetString();
                if(!inventory.Contains(id))throw new InvalidDataException("Ancient work outside reviewed catalogue.");
                Add(ancient,author,id);
            }
        }
        if(ancient.Count==0||medieval.Count==0)
            throw new InvalidDataException("Incomplete historical series manifest.");
        return new(ancient,medieval);
    }
    public static string ForWork(string authorId,string workId)
    {
        var key=(authorId,workId);
        return Known.Value.AncientWorks.Contains(key)?Ancient:
            Known.Value.MedievalWorks.Contains(key)?Medieval:Pending;
    }
    // Author-level helpers retained for callers that only need historical identity.
    public static bool IsMedieval(string authorId)=>Known.Value.MedievalWorks.Any(w=>w.Author==authorId);
    public static string ForAuthor(string authorId)=>IsMedieval(authorId)?Medieval:
        Known.Value.AncientWorks.Any(w=>w.Author==authorId)?Ancient:Pending;
}
