using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf.Services;

public static class CoverArtworkExport
{
    public static byte[] Front(WorkRecord work)=>Render(new BookCoverView{DataContext=work});
    public static byte[] Back(WorkRecord work,BookDetail detail)=>Render(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)});
    private static byte[] Render(FrameworkElement element)
    {
        var size=new Size(A5BookPrintService.Width,A5BookPrintService.Height);
        element.Width=size.Width;element.Height=size.Height;
        element.Measure(size);element.Arrange(new Rect(new Point(0,0),size));element.UpdateLayout();
        const double dpi=192;
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(size.Width*2),(int)Math.Ceiling(size.Height*2),dpi,dpi,PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=new MemoryStream();encoder.Save(output);return output.ToArray();
    }
}
