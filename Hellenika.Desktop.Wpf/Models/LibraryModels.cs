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
    public string DisplayTitle => GreekTypography.UpperTitle(Title);
    public string DisplayAuthor => GreekTypography.UpperTitle(AuthorName);
    public string CoverageText => $"EL {(GreekTotal>0?$"{GreekTranslated}/{GreekTotal}":"—")} · EN {(EnglishTotal>0?$"{EnglishTranslated}/{EnglishTotal}":"—")}";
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
}
public sealed class BookDetail
{
    public IReadOnlyList<ReadingSection> Sections { get; init; } = [];
    public IReadOnlyList<string> BackcoverParagraphs { get; init; } = [];
    public string EditorialNote { get; init; } = "";
}