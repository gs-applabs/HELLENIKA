using System.IO;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>One historical routing manifest. Unlisted authors are candidates for the
/// ancient series, not verified historical classifications.</summary>
public static class CatalogueSeries
{
    public const string Ancient="Αρχαία Ελληνική Γραμματεία · υπό έλεγχο";
    public const string Medieval="Μεσαιωνική Ελληνική Γραμματεία";
    private static readonly Lazy<HashSet<string>> MedievalAuthors=new(Load);
    private static HashSet<string> Load()
    {
        using var stream=typeof(CatalogueSeries).Assembly.GetManifestResourceStream("Hellenika.CatalogueScope.Exclusions.json")
            ??throw new InvalidDataException("Missing historical series manifest.");
        using var doc=JsonDocument.Parse(stream);
        if(doc.RootElement.GetProperty("schema").GetInt32()!=1||
           doc.RootElement.GetProperty("policy").GetString()!="ANCIENT_GREEK_LITERATURE_ONLY"||
           doc.RootElement.GetProperty("target_series").GetString()!=Medieval)
            throw new InvalidDataException("Invalid historical series manifest.");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var entry in doc.RootElement.GetProperty("excluded_authors").EnumerateArray())
        {
            string? id=entry.GetProperty("author_id").GetString();
            if(string.IsNullOrWhiteSpace(id)||!ids.Add(id))
                throw new InvalidDataException("Duplicate or empty historical author ID.");
        }
        if(ids.Count==0)throw new InvalidDataException("Empty historical series manifest.");
        return ids;
    }
    public static bool IsMedieval(string authorId)=>MedievalAuthors.Value.Contains(authorId);
    public static string ForAuthor(string authorId)=>IsMedieval(authorId)?Medieval:Ancient;
}
