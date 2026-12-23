using System.Windows.Controls;
namespace Hellenika.Desktop.Wpf.Views;

/// <summary>
/// A5 portrait (148:210) cover. The exact same visual is used for grid preview
/// and as the cover page of printed/PDF output. Scene art is never cropped.
/// </summary>
public partial class BookCoverView : UserControl
{
    public const double DesignWidth=420;
    public const double DesignHeight=420.0*210/148;
    public BookCoverView()
    {
        InitializeComponent();
        SeriesEmblem.Source=Services.SeriesCoverAssets.Emblem;
    }
}