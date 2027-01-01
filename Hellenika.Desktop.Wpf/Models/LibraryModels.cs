using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Services;
namespace Hellenika.Desktop.Wpf.Models;
public sealed class WorkRecord
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string AuthorId { get; init; }
    public required string AuthorName { get; init; }
    public required string Genre { get; init; }
    public required string Bundle { get; init; }
    public string? EnglishTitle { get; init; }
    public string? RelatedWorkId { get; init; }
    public int GreekTranslated { get; init; }
    public int GreekTotal { get; init; }
    public int EnglishTranslated { get; init; }
    public int EnglishTotal { get; init; }
    private string? _searchKey;
    /// <summary>Everything the library search looks at, folded once per work.</summary>
    public string SearchKey => _searchKey ??= GreekAlphabet.Key($"{Title} {EnglishTitle} {AuthorName} {Genre}");
    // Only the trusted volume factory assigns a parent identity.
    internal string? ParentCatalogueWorkId { get; init; }
    public bool IsMedievalSeries => EditorialSeries==CatalogueSeries.Medieval;
    public string EditorialSeries => CatalogueSeries.ForWork(AuthorId,ParentCatalogueWorkId??Id);
    public string SeriesHeading => EditorialSeries switch
    {
        CatalogueSeries.Medieval=>"ΜΕΣΑΙΩΝΙΚΗ ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ",
        CatalogueSeries.Ancient=>"ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ",
        _=>"ΕΡΓΟ ΥΠΟ ΕΞΑΚΡΙΒΩΣΗ"
    };
    public string DisplayTitle => GreekTypography.UpperTitle(Title);
    public string DisplayAuthor => GreekTypography.UpperTitle(AuthorName);
    public string CoverageText => $"EL {(GreekTotal>0?$"{GreekTranslated}/{GreekTotal}":"—")} · EN {(EnglishTotal>0?$"{EnglishTranslated}/{EnglishTotal}":"—")}";
    private readonly BitmapImage? _frontArtwork;
    private readonly BitmapImage? _backArtwork;
    public BitmapImage? FrontArtwork { get => _frontArtwork ?? ThucydidesEditions.StandaloneArt(Id).Front; init => _frontArtwork=value; }
    public BitmapImage? BackArtwork { get => _backArtwork ?? ThucydidesEditions.StandaloneArt(Id).Back; init => _backArtwork=value; }
    public BitmapImage? CoverImage { get; set; }
    public BitmapImage? SeriesSeal { get; set; }
    public BitmapImage? AuthorPortrait { get; set; }
    public string IllustrationCaption { get; set; } = "";
}
public sealed class AuthorIndexItem
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public int WorkCount { get; init; }
    public string Caption => $"{Name} · {WorkCount} έργα";
}
public sealed class AlphabetEntry
{
    public required string Label { get; init; }
    public string? Letter { get; init; }
}
public sealed class ReadingSection
{
    public string Ref { get; init; } = "";
    public string Label { get; init; } = "";
    public string DisplayLabel => GreekTypography.UpperTitle(Label);
    public string Ancient { get; init; } = "";
    public string Modern { get; init; } = "";
    public string English { get; init; } = "";
    public string EnglishSource { get; init; } = "";
    public string Explanation { get; init; } = "";
    // Editorial recovery is a draft reading, not the immutable original.
    public string SourceRecoveryNote { get; init; } = "";
    public bool HasRecoveredSource => !string.IsNullOrWhiteSpace(SourceRecoveryNote);
    public const string SourceRecoveryNotice = "[Αποκατεστημένη ανάγνωση · εκκρεμεί ανεξάρτητος φιλολογικός έλεγχος]";
    public string AncientForEdition => HasRecoveredSource && !string.IsNullOrWhiteSpace(Ancient) ? SourceRecoveryNotice + "\n" + Ancient : Ancient;
    public string EditionExplanation => string.Join("\n\n",new[]{Explanation,
        HasRecoveredSource ? SourceRecoveryNotice + "\n" + SourceRecoveryNote : ""}.Where(s=>!string.IsNullOrWhiteSpace(s)));
    /// <summary>The corpus marks these translations as not yet philologically reviewed.</summary>
    public bool ModernDraft { get; init; }
    public bool EnglishDraft { get; init; }
    public const string ModernDraftNotice = "[Πρόχειρη μετάφραση · χωρίς φιλολογικό έλεγχο]";
    public const string EnglishDraftNotice = "[Draft translation · not philologically reviewed]";
    /// <summary>Text for exports and print: a draft always carries its notice with it.</summary>
    public string ModernForEdition => ModernDraft && !string.IsNullOrWhiteSpace(Modern) ? ModernDraftNotice + "\n" + Modern : Modern;
    public string EnglishForEdition => EnglishDraft && !string.IsNullOrWhiteSpace(English) ? EnglishDraftNotice + "\n" + English : English;
}
/// <summary>Where a text of the edition comes from and under which licence, as recorded in the corpus.</summary>
public sealed record SourceCredit(string Language, string Role, string Label, string License, string Url, string LicenseUrl, string Credit)
{
    public string Text => string.Join("\n", new[] {
        Role + (Label.Length > 0 ? ": " + Label : ""),
        Credit,
        License.Length > 0 ? "Άδεια: " + License : "",
        LicenseUrl,
        Url.Length > 0 ? "Πηγή: " + Url : ""
    }.Where(line => !string.IsNullOrWhiteSpace(line)));
}
public sealed class BookDetail
{
    public IReadOnlyList<ReadingSection> Sections { get; init; } = [];
    public IReadOnlyList<string> BackcoverParagraphs { get; init; } = [];
    public string EditorialNote { get; init; } = "";
    public IReadOnlyList<SourceCredit> Sources { get; init; } = [];
    public const string SourcesHeading = "ΠΗΓΕΣ ΚΑΙ ΑΔΕΙΕΣ";
    /// <summary>The credits an edition in this reading mode must carry: the original and every translation it prints.</summary>
    public IReadOnlyList<SourceCredit> SourcesFor(string mode)
    {
        bool english = mode.Contains("English", StringComparison.Ordinal);
        bool modern = mode.Contains("Νέα ελληνικά", StringComparison.Ordinal) || (mode.StartsWith("Παράλληλα", StringComparison.Ordinal) && !english);
        // The original is always credited: translations are made from it.
        return Sources.Where(s => s.Language == "grc" || (s.Language == "en" && english) || (s.Language == "el" && modern)).ToArray();
    }
    public string SourcesText(string mode) => string.Join("\n\n", SourcesFor(mode).Select(s => s.Text));
}