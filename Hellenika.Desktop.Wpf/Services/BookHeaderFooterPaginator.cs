using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Repeats uppercase author/title and editorial-note label on each print page.
/// Edition-specific annotations are printed immediately after the corresponding section.
/// This decorator does not invent page-specific textual witnesses.</summary>
public sealed class BookHeaderFooterPaginator(DocumentPaginator source,string author,string title,string footerNote,bool backCoverLast=false):DocumentPaginator
{
    public override bool IsPageCountValid=>source.IsPageCountValid;
    public override int PageCount=>source.PageCount;
    public override Size PageSize {get=>source.PageSize;set=>source.PageSize=value;}
    public override IDocumentPaginatorSource Source=>source.Source;
    public override void ComputePageCount()=>source.ComputePageCount();
    public override DocumentPage GetPage(int number)
    {
        var page=source.GetPage(number);
        if(page==DocumentPage.Missing)return page;
        var size=source.PageSize;
        var root=new ContainerVisual();root.Children.Add(page.Visual);
        if(number==0 || (backCoverLast && source.IsPageCountValid && number==source.PageCount-1))
            return new DocumentPage(root,size,page.BleedBox,page.ContentBox); // full A5 cover faces
        var decoration=new DrawingVisual();
        using(var dc=decoration.RenderOpen())
        {
            var brush=new SolidColorBrush(Color.FromRgb(43,60,75));
            var muted=new SolidColorBrush(Color.FromRgb(117,105,88));
            brush.Freeze();muted.Freeze();
            var culture=CultureInfo.GetCultureInfo("el-GR");
            var header=$"{GreekTypography.UpperTitle(author)}  |  {GreekTypography.UpperTitle(title)}";
            var top=new FormattedText(header,culture,FlowDirection.LeftToRight,new Typeface("Georgia"),10,brush,1)
            { MaxTextWidth=Math.Max(110,size.Width-60),Trimming=TextTrimming.CharacterEllipsis };
            dc.DrawText(top,new Point((size.Width-top.Width)/2,15));
            dc.DrawLine(new Pen(muted,.7),new Point(26,36),new Point(size.Width-26,36));
            dc.DrawLine(new Pen(muted,.7),new Point(26,size.Height-52),new Point(size.Width-26,size.Height-52));
            var note=string.IsNullOrWhiteSpace(footerNote)?"ΣΗΜΕΙΩΣΕΙΣ / ΕΠΕΞΗΓΗΣΕΙΣ: βλ. σχόλια στις αντίστοιχες ενότητες":
                "ΕΚΔΟΤΙΚΗ ΣΗΜΕΙΩΣΗ: "+footerNote.Replace("\r", " ").Replace("\n", " ");
            var bottom=new FormattedText(note,culture,FlowDirection.LeftToRight,new Typeface("Georgia"),8.2,muted,1)
            { MaxTextWidth=Math.Max(110,size.Width-96),MaxTextHeight=33,Trimming=TextTrimming.CharacterEllipsis };
            dc.DrawText(bottom,new Point(28,size.Height-44));
            var pageNumber=new FormattedText((number+1).ToString(culture),culture,FlowDirection.LeftToRight,new Typeface("Georgia"),9,brush,1);
            dc.DrawText(pageNumber,new Point((size.Width-pageNumber.Width)/2,size.Height-39));
        }
        root.Children.Add(decoration);
        return new DocumentPage(root,size,page.BleedBox,page.ContentBox);
    }
}