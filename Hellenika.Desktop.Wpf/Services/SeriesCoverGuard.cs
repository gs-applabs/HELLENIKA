using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Validate the shared R5 Γ visual at physical A5 size before print or export.</summary>
internal static class SeriesCoverGuard
{
    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        if(node is UIElement e&&e.Visibility!=Visibility.Visible)yield break;
        yield return node;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var child in Descendants(VisualTreeHelper.GetChild(node,i)))yield return child;
    }

    internal static void Validate(FrameworkElement face)
    {
        if(face is not BookCoverView&&face is not BookBackcoverView)return;
        var size=new Size(A5BookPrintService.Width,A5BookPrintService.Height);
        face.Width=size.Width;face.Height=size.Height;
        face.Measure(size);face.Arrange(new Rect(new Point(),size));face.UpdateLayout();
        var safe=new Rect(5*96/25.4,5*96/25.4,size.Width-10*96/25.4,size.Height-10*96/25.4);
        bool isMedieval=face.DataContext switch
        {
            WorkRecord work=>work.IsMedievalSeries,
            BackcoverPrintData data=>data.IsMedievalSeries,
            _=>throw new InvalidDataException("Δεν αναγνωρίζεται η εκδοτική σειρά της μακέτας.")
        };
        if(face.FindName("CoverSurface") is not Grid coverSurface||coverSurface.Background is not SolidColorBrush seriesBrush||
           seriesBrush.Color!=ExpectedSeriesColor(isMedieval))
            throw new InvalidDataException("Λανθασμένη χρωματική ταυτότητα εκδοτικής σειράς.");
        if(face.FindName("SeriesEmblem") is not Image {Source:BitmapSource emblem}||emblem.PixelWidth<248)
            throw new InvalidDataException("Λείπει το εγκεκριμένο εκδοτικό έμβλημα R4.");
        foreach(string name in new[]{"AuthorText","TitleText"})
            if(face.FindName(name) is not TextBlock text||string.IsNullOrWhiteSpace(text.Text))
                throw new InvalidDataException("Λείπει τίτλος ή συγγραφέας από τη μακέτα Α5.");
        if(face is BookCoverView)
        {
            if(face.FindName("IllustrationSlot")!=null||face.FindName("TitleOrnament") is not FrameworkElement ornament||
               face.FindName("TitleText") is not FrameworkElement title||face.FindName("AuthorText") is not FrameworkElement author)
                throw new InvalidDataException("Μη έγκυρη μακέτα εξωφύλλου Γ.");
            Rect Bounds(FrameworkElement element)=>element.TransformToAncestor(face).TransformBounds(new Rect(new Point(),element.RenderSize));
            var titleBounds=Bounds(title);var authorBounds=Bounds(author);var ornamentBounds=Bounds(ornament);
            if(!safe.Contains(ornamentBounds)||titleBounds.Bottom>ornamentBounds.Top||authorBounds.Bottom>titleBounds.Top)
                throw new InvalidDataException("Επικάλυψη τίτλου, συγγραφέα ή διακοσμητικού Γ.");
        }
        if(face is BookBackcoverView)
        {
            bool medieval=(face.DataContext as BackcoverPrintData)?.IsMedievalSeries==true;
            if(face.FindName("AncientAmphora") is not FrameworkElement amphora||
               face.FindName("MedievalCodex") is not FrameworkElement codex||
               face.FindName("MedievalWritingSet") is not FrameworkElement writingSet||
               amphora.Visibility!=(medieval?Visibility.Collapsed:Visibility.Visible)||
               codex.Visibility!=(medieval?Visibility.Visible:Visibility.Collapsed)||
               writingSet.Visibility!=(medieval?Visibility.Visible:Visibility.Collapsed)||
               face.FindName("MedievalInkwell")==null||face.FindName("QuillFeather")==null)
                throw new InvalidDataException("Λανθασμένο διακοσμητικό εκδοτικής σειράς.");
            if(face.FindName("SeriesBackMotif") is not FrameworkElement motif||
               face.FindName("SynopsisSlot") is not FrameworkElement synopsis)
                throw new InvalidDataException("Λείπει η εγκεκριμένη διάταξη οπισθοφύλλου Α.");
            var motifBounds=motif.TransformToAncestor(face).TransformBounds(new Rect(new Point(),motif.RenderSize));
            var synopsisBounds=synopsis.TransformToAncestor(face).TransformBounds(new Rect(new Point(),synopsis.RenderSize));
            double mm=96/25.4;
            // The series-specific physical slot is measured independently of the inner Viewbox's
            // aspect ratio. Permit at most one 96-DPI device pixel of layout variation.
            const double tolerance=1.0;
            double gap=motifBounds.Top-synopsisBounds.Bottom;
            if(!safe.Contains(motifBounds)||!safe.Contains(synopsisBounds)||
               Math.Abs(motifBounds.Width-(medieval?34:18)*mm)>tolerance||
               Math.Abs(motifBounds.Height-19*mm)>tolerance||
               Math.Abs(motifBounds.Top-162*mm)>tolerance||
               Math.Abs(motifBounds.Left+motifBounds.Width/2-size.Width/2)>tolerance||
               gap<2*mm)
                throw new InvalidDataException(FormattableString.Invariant(
                    $"Μη ασφαλής χωροθέτηση του διακοσμητικού εκδοτικής σειράς: x={motifBounds.Left/mm:F3}, y={motifBounds.Top/mm:F3}, w={motifBounds.Width/mm:F3}, h={motifBounds.Height/mm:F3}, gap={gap/mm:F3} mm."));
        }
        foreach(var node in Descendants(face))
        {
            if(node is not TextBlock text||string.IsNullOrWhiteSpace(text.Text)||
               text.Tag is not string tag||!tag.StartsWith("series-min-",StringComparison.Ordinal))continue;
            var transform=text.TransformToAncestor(face);
            var from=transform.Transform(new Point(0,0));var to=transform.Transform(new Point(0,text.FontSize));
            double pt=(to-from).Length*72/96;
            double minimum=double.Parse(tag.Substring("series-min-".Length),CultureInfo.InvariantCulture);
            var bounds=transform.TransformBounds(new Rect(new Point(),text.RenderSize));
            if(pt+0.03<minimum||bounds.Width<=0||bounds.Height<=0||!safe.Contains(bounds))
                throw new InvalidDataException($"Η μακέτα Α5 δεν χωρά με το ελάχιστο μέγεθος {minimum:0.##} pt. Ελέγξτε τίτλο ή σύνοψη πριν από την εκτύπωση.");
        }
    }

    private static Color ExpectedSeriesColor(bool medieval)=>medieval?Color.FromRgb(0x24,0x36,0x5B):Color.FromRgb(0x17,0x2E,0x33);

    // Synthetic geometry fixture: the resource is used as a test bitmap only, never as a production portrait.
    internal static void VerifyFixture()
    {
        var bitmap=SeriesCoverAssets.Emblem;
        foreach(bool medieval in new[]{false,true})
        foreach(bool portrait in new[]{false,true})
        {
            var work=new WorkRecord{Id=medieval?"ttc-aa":"abe-ac",AuthorId=medieval?"ttc":"abe",AuthorName="ΔΟΚΙΜΗ ΣΥΓΓΡΑΦΕΑ",
                Title="ΔΟΚΙΜΗ ΤΙΤΛΟΥ",Genre="fixture",Bundle="fixture",AuthorPortrait=portrait?bitmap:null,CoverImage=bitmap,
                IllustrationCaption="ΔΟΚΙΜΑΣΤΙΚΗ ΕΙΚΟΝΑ"};
            var front=new BookCoverView{DataContext=work};
            var rendered=CoverArtworkExport.RenderBitmap(front);
            if(rendered.PixelWidth!=(int)Math.Ceiling(A5BookPrintService.Width*300/96)||
               rendered.PixelHeight!=(int)Math.Ceiling(A5BookPrintService.Height*300/96))
                throw new InvalidDataException("Incorrect R4 raster dimensions.");
            var slot=(FrameworkElement)front.FindName("PortraitSlot");
            if(slot.Visibility!=(portrait?Visibility.Visible:Visibility.Collapsed))
                throw new InvalidDataException("R4 portrait did not collapse.");
            if(front.FindName("IllustrationSlot")!=null||front.FindName("TitleOrnament")==null)
                throw new InvalidDataException("R5 Γ must not render a work illustration.");
            // A historical illustration must not influence the new cover pixels.
            work.CoverImage=null;work.IllustrationCaption="";
            var withoutArt=CoverArtworkExport.RenderBitmap(new BookCoverView{DataContext=work});
            int stride=rendered.PixelWidth*4;
            byte[] before=new byte[stride*rendered.PixelHeight],after=new byte[stride*withoutArt.PixelHeight];
            rendered.CopyPixels(before,stride,0);withoutArt.CopyPixels(after,stride,0);
            if(!before.SequenceEqual(after))throw new InvalidDataException("Legacy scene affected Γ cover.");
            var detail=new BookDetail{BackcoverParagraphs=["Πρώτη δοκιμαστική παράγραφος.","Δεύτερη δοκιμαστική παράγραφος."]};
            var back=new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)};
            _=CoverArtworkExport.RenderBitmap(back);
            foreach(var face in new FrameworkElement[]{front,back})
                if(face.FindName("CoverSurface") is not Grid surface||
                   surface.Background is not SolidColorBrush brush||
                   brush.Color!=ExpectedSeriesColor(medieval))
                    throw new InvalidDataException("Incorrect editorial series palette.");
        }
    }
}
