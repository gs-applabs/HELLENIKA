using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    // One validation contract for the main print menu and the already-rendered
    // A5 preview. A missing or ambiguous ticket is not a verified paper size.
    internal static bool IsA5Portrait15(PageMediaSize? media,PageOrientation? orientation)
    {
        if(media==null||orientation!=PageOrientation.Portrait)return false;
        if(media.Width is double width&&media.Height is double height)
            return double.IsFinite(width)&&double.IsFinite(height)&&
                Math.Abs(width-A5BookPrintService.Width)<=10&&Math.Abs(height-A5BookPrintService.Height)<=10&&
                (media.PageMediaSizeName is null or PageMediaSizeName.Unknown or PageMediaSizeName.ISOA5);
        return media.PageMediaSizeName==PageMediaSizeName.ISOA5&&media.Width==null&&media.Height==null;
    }

    private static void PrintA5Document15(Window owner,FixedDocument document,string title)
    {
        try
        {
            var dialog=new PrintDialog();
            var ticket=dialog.PrintTicket??new PrintTicket();
            ticket.PageMediaSize=new PageMediaSize(PageMediaSizeName.ISOA5);
            ticket.PageOrientation=PageOrientation.Portrait;
            dialog.PrintTicket=ticket;
            // Windows presents the installed system printers, including
            // Microsoft Print to PDF when available. No hardcoded device.
            if(dialog.ShowDialog()!=true)return;
            var queue=dialog.PrintQueue;
            if(queue==null||dialog.PrintTicket==null)
            {
                MessageBox.Show(owner,"Δεν επιβεβαιώθηκε εκτυπωτής ή ρύθμιση χαρτιού. Δεν έγινε εκτύπωση.","Εκτύπωση Α5",MessageBoxButton.OK,MessageBoxImage.Warning);
                return;
            }
            var validated=queue.MergeAndValidatePrintTicket(queue.DefaultPrintTicket,dialog.PrintTicket).ValidatedPrintTicket;
            if(!IsA5Portrait15(validated.PageMediaSize,validated.PageOrientation))
            {
                MessageBox.Show(owner,"Ο επιλεγμένος εκτυπωτής δεν επιβεβαίωσε χαρτί ISO A5 (148 × 210 mm) σε κατακόρυφο προσανατολισμό. Η εκτύπωση ακυρώθηκε για να διατηρηθούν τα περιθώρια.","Έλεγχος εκτύπωσης",MessageBoxButton.OK,MessageBoxImage.Warning);
                return;
            }
            dialog.PrintTicket=validated;
            dialog.PrintDocument(document.DocumentPaginator,"Ἑλληνικὴ Γραμματεία · A5 · "+title);
        }
        catch(Exception ex)
        {
            MessageBox.Show(owner,"Αποτυχία εκτύπωσης: "+ex.Message,"Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Error);
        }
    }
}
