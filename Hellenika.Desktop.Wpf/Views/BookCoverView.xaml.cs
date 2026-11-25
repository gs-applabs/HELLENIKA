using System.Windows.Controls;
namespace Hellenika.Desktop.Wpf.Views;

/// <summary>
/// A5 portrait (420:594) cover. The exact same visual is used for grid preview
/// and as the cover page of printed/PDF output. Scene art is never cropped.
/// </summary>
public partial class BookCoverView : UserControl
{
    public const double DesignWidth=420;
    public const double DesignHeight=594;
    public BookCoverView() => InitializeComponent();
}