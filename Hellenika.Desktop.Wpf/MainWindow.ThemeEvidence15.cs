using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    internal void CaptureThemeMatrix15(string folder)
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        var oldTheme=ThemeManager.Current;
        bool oldMotion=App15IconMotion.UserReduced;
        int oldPaper=ThemeManager.ReaderPaperMode;
        var rows=new List<object>();
        try
        {
            ThemeManager.SetReducedMotion(true);
            ThemeManager.SetReaderPaper(0);
            foreach(var mode in Enum.GetValues<Services.ThemeMode>())
            {
                ThemeManager.Apply(mode);
                ThemeButton.Content=ThemeManager.Label;
                ThemeManager.ApplyTitleBar(this);
                string name=$"theme-{(int)mode:D2}-{mode}.png";
                CaptureVisualEvidence15(folder,name);
                var dpi=VisualTreeHelper.GetDpi(this);
                rows.Add(new{kind="native-theme",file=name,requestedTheme=mode.ToString(),
                    effectiveTheme=SystemParameters.HighContrast?"Contrast":mode.ToString(),
                    widthDip=ActualWidth,heightDip=ActualHeight,
                    nativeDpiX=dpi.PixelsPerInchX,nativeDpiY=dpi.PixelsPerInchY,
                    reducedMotion=App15IconMotion.UserReduced});
            }
            ThemeManager.Apply(Services.ThemeMode.Parchment);
            ThemeButton.Content=ThemeManager.Label;
            ThemeManager.ApplyTitleBar(this);
            foreach(double scale in new[]{1.0,1.25,1.5,1.75,2.0})
            {
                string name=$"raster-{scale*100:000}.png";
                CaptureVisualEvidence15(folder,name,scale);
                var dpi=VisualTreeHelper.GetDpi(this);
                rows.Add(new{kind="raster-only-not-monitor-dpi",file=name,renderDpi=96*scale,
                    widthDip=ActualWidth,heightDip=ActualHeight,
                    nativeDpiX=dpi.PixelsPerInchX,nativeDpiY=dpi.PixelsPerInchY});
            }
            File.WriteAllText(Path.Combine(folder,"theme-matrix.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
        }
        finally
        {
            ThemeManager.SetReaderPaper(oldPaper);
            ThemeManager.SetReducedMotion(oldMotion);
            ThemeManager.Apply(oldTheme);
            ThemeButton.Content=ThemeManager.Label;
            ThemeManager.ApplyTitleBar(this);
        }
    }
}
