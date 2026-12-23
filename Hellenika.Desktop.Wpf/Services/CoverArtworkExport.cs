using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf.Services;

public static class CoverArtworkExport
{
    // Keep only the most recent composition for each face on this WPF thread.
    // Key by displayed content so navigating or editing a book invalidates the image.
    [ThreadStatic] private static (object Key,byte[] Bytes)? lastFront;
    [ThreadStatic] private static (object Key,byte[] Bytes)? lastBack;

    public static byte[] Front(WorkRecord work)
    {
        var key=new { work.DisplayTitle,work.DisplayAuthor,
            work.SeriesSeal,work.AuthorPortrait,work.CoverImage,work.IllustrationCaption };
        if(lastFront is not { } entry||!entry.Key.Equals(key))
            lastFront=(key,Render(new BookCoverView{DataContext=work}));
        return (byte[])lastFront.Value.Bytes.Clone();
    }

    public static byte[] Back(WorkRecord work,BookDetail detail)
    {
        var data=new BackcoverPrintData(work,detail);
        var key=new { data.SelectedTitleUpper,data.SelectedAuthorUpper,
            data.BackcoverOne,data.BackcoverTwo,data.BackcoverText,data.HasBackcover };
        if(lastBack is not { } entry||!entry.Key.Equals(key))
            lastBack=(key,Render(new BookBackcoverView{DataContext=data}));
        return (byte[])lastBack.Value.Bytes.Clone();
    }
    internal static RenderTargetBitmap RenderBitmap(FrameworkElement element,double dpi=300)
    {
        var size=new Size(A5BookPrintService.Width,A5BookPrintService.Height);
        element.Width=size.Width;element.Height=size.Height;
        element.Measure(size);element.Arrange(new Rect(new Point(0,0),size));element.UpdateLayout();
        SeriesCoverGuard.Validate(element);
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(size.Width*dpi/96),(int)Math.Ceiling(size.Height*dpi/96),dpi,dpi,PixelFormats.Pbgra32);
        bitmap.Render(element);return bitmap;
    }
    private static byte[] Render(FrameworkElement element)
    {
        var bitmap=RenderBitmap(element);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=new MemoryStream();encoder.Save(output);return output.ToArray();
    }
}
