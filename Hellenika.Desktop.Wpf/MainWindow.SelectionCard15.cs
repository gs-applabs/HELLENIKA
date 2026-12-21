using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    // One existing selection card, not a second set of commands or a new visual identity.
    private const double SelectionCardCompactWidth15 = 620;
    private void SelectionCard15_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged && SelectionCardActions15 != null)
            UpdateSelectionCard15(e.NewSize.Width);
    }

    private void UpdateSelectionCard15(double width)
    {
        bool compact = width < SelectionCardCompactWidth15;
        if (compact == (Grid.GetRow(SelectionCardActions15) == 1)) return;
        Grid.SetRow(SelectionCardActions15, compact ? 1 : 0);
        Grid.SetColumn(SelectionCardActions15, compact ? 0 : 2);
        Grid.SetColumnSpan(SelectionCardActions15, compact ? 3 : 1);
        SelectionCardActions15.Orientation = compact ? Orientation.Horizontal : Orientation.Vertical;
        SelectionCardActions15.Margin = compact ? new Thickness(0, 8, 0, 0) : new Thickness(8, 0, 0, 0);
    }

    internal void VerifySelectionCard15()
    {
        try
        {
            UpdateSelectionCard15(900);
            if (Grid.GetRow(SelectionCardActions15) != 0 ||
                Grid.GetColumn(SelectionCardActions15) != 2 ||
                Grid.GetColumnSpan(SelectionCardActions15) != 1 ||
                SelectionCardActions15.Orientation != Orientation.Vertical)
                throw new InvalidOperationException("Wide selection card");
            UpdateSelectionCard15(500);
            if (Grid.GetRow(SelectionCardActions15) != 1 ||
                Grid.GetColumn(SelectionCardActions15) != 0 ||
                Grid.GetColumnSpan(SelectionCardActions15) != 3 ||
                SelectionCardActions15.Orientation != Orientation.Horizontal ||
                SelectionCardActions15.Children.Count != 5)
                throw new InvalidOperationException("Compact selection card");
        }
        finally { UpdateSelectionCard15(SelectionCardGrid15.ActualWidth); }
    }

    // Only the isolated --smoke-ui route calls this; no user screenshots or profile data.
    internal void CaptureVisualEvidence15(string folder, string file, double? renderScale=null)=>
        CaptureWindowVisualEvidence15(this,folder,file,renderScale);

    private static void CaptureWindowVisualEvidence15(Window window,string folder,string file,double? renderScale=null)
    {
        if (!ProfilePaths.IsTest) throw new InvalidOperationException("Visual evidence requires isolated smoke profile");
        window.UpdateLayout();
        var frame = new DispatcherFrame();
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
        window.UpdateLayout();
        if (window.Content is not FrameworkElement surface || surface.ActualWidth <= 0 || surface.ActualHeight <= 0)
            throw new InvalidOperationException("Visual evidence surface has no layout");
        var dpi = VisualTreeHelper.GetDpi(surface);
        double sx=renderScale??dpi.DpiScaleX, sy=renderScale??dpi.DpiScaleY;
        if(!double.IsFinite(sx)||!double.IsFinite(sy)||sx<=0||sy<=0||sx>4||sy>4)
            throw new InvalidOperationException("Invalid evidence scale");
        int width = checked((int)Math.Ceiling(surface.ActualWidth * sx));
        int height = checked((int)Math.Ceiling(surface.ActualHeight * sy));
        if (width > 8192 || height > 8192) throw new InvalidOperationException("Visual evidence exceeds bounds");
        // Render-scale overrides exercise raster output, not Windows per-monitor DPI changes.
        var bitmap = new RenderTargetBitmap(width, height, sx*96, sy*96, PixelFormats.Pbgra32);
        bitmap.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(folder);
        using var output = File.Create(Path.Combine(folder, file));
        encoder.Save(output);
    }
}
