using System.IO;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Same verified R4 artwork for every host, including STA tests without an Application.</summary>
internal static class SeriesCoverAssets
{
    private const string ExpectedSha256="58d0ad2629b7ef1507d16eea5ded8571638ff4d929fe88e770e9e37510207f90";
    private static readonly Lazy<BitmapImage> Asset=new(Load);
    internal static BitmapImage Emblem=>Asset.Value;
    private static BitmapImage Load()
    {
        using var stream=typeof(SeriesCoverAssets).Assembly.GetManifestResourceStream("Hellenika.SeriesCover.R4.Emblem")
            ??throw new InvalidDataException("Missing embedded R4 emblem.");
        using var buffer=new MemoryStream();
        stream.CopyTo(buffer);
        if(!string.Equals(Convert.ToHexString(SHA256.HashData(buffer.ToArray())),ExpectedSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("R4 emblem checksum mismatch.");
        buffer.Position=0;
        var image=new BitmapImage();
        image.BeginInit();
        image.CacheOption=BitmapCacheOption.OnLoad;
        image.StreamSource=buffer;
        image.EndInit();
        if(image.PixelWidth!=256||image.PixelHeight!=256)throw new InvalidDataException("R4 emblem dimensions mismatch.");
        image.Freeze();
        return image;
    }
}
