using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf.Models;

public sealed partial class WorkRecord
{
    private readonly BitmapImage? _frontArtwork;
    private readonly BitmapImage? _backArtwork;
    public BitmapImage? FrontArtwork { get => _frontArtwork ?? ThucydidesEditions.StandaloneArt(Id).Front; init => _frontArtwork=value; }
    public BitmapImage? BackArtwork { get => _backArtwork ?? ThucydidesEditions.StandaloneArt(Id).Back; init => _backArtwork=value; }
    public BitmapImage? CoverImage { get; set; }
    public BitmapImage? SeriesSeal { get; set; }
    public BitmapImage? AuthorPortrait { get; set; }
}
