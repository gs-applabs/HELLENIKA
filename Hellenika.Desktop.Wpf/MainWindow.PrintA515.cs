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
            dialog.UserPageRangeEnabled=true;
            dialog.MinPage=1;
            dialog.MaxPage=(uint)document.Pages.Count;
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
            DocumentPaginator pages=dialog.PageRangeSelection==PageRangeSelection.UserPages
                ?new PageRangePaginator15(document.DocumentPaginator,dialog.PageRange.PageFrom,dialog.PageRange.PageTo)
                :document.DocumentPaginator;
            dialog.PrintDocument(pages,"Ἑλληνικὴ Γραμματεία · A5 · "+title);
        }
        catch(Exception ex)
        {
            MessageBox.Show(owner,"Αποτυχία εκτύπωσης: "+ex.Message,"Ἑλληνικὴ Γραμματεία",MessageBoxButton.OK,MessageBoxImage.Error);
        }
    }

    /// <summary>Prints only the chosen pages of the already measured A5 document.</summary>
    internal sealed class PageRangePaginator15 : DocumentPaginator
    {
        private readonly DocumentPaginator _inner;
        private readonly int _first,_count;
        internal PageRangePaginator15(DocumentPaginator inner,int from,int to)
        {
            _inner=inner;
            if(!inner.IsPageCountValid)inner.ComputePageCount();
            int first=Math.Max(1,Math.Min(from,to)),last=Math.Min(inner.PageCount,Math.Max(from,to));
            if(first>last)throw new ArgumentOutOfRangeException(nameof(from),"Η περιοχή σελίδων είναι εκτός του βιβλίου.");
            _first=first-1;_count=last-first+1;
        }
        public override DocumentPage GetPage(int pageNumber)=>_inner.GetPage(_first+pageNumber);
        public override bool IsPageCountValid=>true;
        public override int PageCount=>_count;
        public override Size PageSize{get=>_inner.PageSize;set=>_inner.PageSize=value;}
        public override IDocumentPaginatorSource Source=>_inner.Source;
    }
}
