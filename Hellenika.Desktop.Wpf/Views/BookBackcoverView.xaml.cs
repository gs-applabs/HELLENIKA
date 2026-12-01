using System.Windows.Controls;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;
namespace Hellenika.Desktop.Wpf.Views;
public partial class BookBackcoverView : UserControl
{
    public BookBackcoverView()=>InitializeComponent();
    public const double DesignWidth=420;
    public const double DesignHeight=420.0*210/148;
}
/// <summary>The exact on-screen back-cover composition is reused for A5 printing.</summary>
public sealed class BackcoverPrintData(WorkRecord work, BookDetail detail)
{
    public System.Windows.Media.Imaging.BitmapImage? BackArtwork=>work.BackArtwork;
    public string SelectedTitleUpper=>GreekTypography.UpperTitle(work.Title);
    public string SelectedAuthorUpper=>GreekTypography.UpperTitle(work.AuthorName);
    public string BackcoverOne=>detail.BackcoverParagraphs.FirstOrDefault()??"";
    public string BackcoverTwo=>detail.BackcoverParagraphs.Skip(1).FirstOrDefault()??"";
    public string BackcoverText=>detail.BackcoverParagraphs.Count<2
      ?"ΔΕΝ ΕΧΕΙ ΚΑΤΑΧΩΡΙΣΤΕΙ ΑΚΟΜΗ ΤΕΚΜΗΡΙΩΜΕΝΗ ΣΥΝΟΨΗ ΓΙΑ ΑΥΤΟ ΤΟ ΕΡΓΟ.":"";
    public bool HasBackcover=>detail.BackcoverParagraphs.Count>=2;
}