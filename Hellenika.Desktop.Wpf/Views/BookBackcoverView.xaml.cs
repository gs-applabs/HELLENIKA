using System.Windows.Controls;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;
namespace Hellenika.Desktop.Wpf.Views;
public partial class BookBackcoverView : UserControl
{
    public BookBackcoverView()
    {
        InitializeComponent();
        SeriesEmblem.Source=SeriesCoverAssets.Emblem;
    }
    public const double DesignWidth=420;
    public const double DesignHeight=420.0*210/148;
}
/// <summary>The exact on-screen back-cover composition is reused for A5 printing.</summary>
public sealed class BackcoverPrintData(WorkRecord work, BookDetail detail)
{
    public System.Windows.Media.Imaging.BitmapImage? BackArtwork=>work.BackArtwork;
    public bool IsMedievalSeries=>work.IsMedievalSeries;
    public string SeriesHeading=>work.SeriesHeading;
    public string SelectedTitleUpper=>GreekTypography.UpperTitle(work.Title);
    public string SelectedAuthorUpper=>GreekTypography.UpperTitle(work.AuthorName);
    public string BackcoverOne=>detail.BackcoverParagraphs.FirstOrDefault()??"";
    public string BackcoverTwo=>string.Join("\n\n",detail.BackcoverParagraphs.Skip(1));
    public string BackcoverText=>HasBackcover?"":"ΕΚΚΡΕΜΕΙ ΕΠΙΜΕΛΕΙΑ ΤΕΚΜΗΡΙΩΜΕΝΗΣ ΣΥΝΟΨΗΣ ΔΥΟ ΠΑΡΑΓΡΑΦΩΝ.";
    public bool HasBackcover=>detail.BackcoverParagraphs.Count==2&&detail.BackcoverParagraphs.All(p=>!string.IsNullOrWhiteSpace(p));
}