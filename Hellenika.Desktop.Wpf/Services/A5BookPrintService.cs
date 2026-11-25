using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>
/// Print-stable ISO A5 portrait leaves, 148 x 210 mm at 96 DIPs/inch.
/// Parallel mode allocates entire EVEN (left/verso) pages to the Greek original
/// and ODD (right/recto) pages to a chosen translation. Text is measured and
/// paginated before a page is emitted, so it cannot be silently clipped.
/// EPUB is deliberately reflowable; fixed-page requirements apply to print/PDF.
/// </summary>
public static class A5BookPrintService
{
    public const double Width = 148.0 * 96.0 / 25.4;
    public const double Height = 210.0 * 96.0 / 25.4;
    private const double Pt = 96.0 / 72.0;
    private static double Mm(double n) => n * 96.0 / 25.4;
    private static readonly CultureInfo Greek=CultureInfo.GetCultureInfo("el-GR");
    private static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(34,45,54));
    private static readonly Brush SoftInk=new SolidColorBrush(Color.FromRgb(98,92,84));
    private static readonly Brush Paper=new SolidColorBrush(Color.FromRgb(253,250,241));
    private static readonly Brush Rule=new SolidColorBrush(Color.FromRgb(185,159,114));
    private static bool IsParallel(string mode)=>mode.StartsWith("Παράλληλα",StringComparison.Ordinal);
    private static bool IsEnglish(string mode)=>mode.Contains("English",StringComparison.Ordinal);
    private static string Translation(ReadingSection section,string mode)=>IsEnglish(mode)?section.English:section.Modern;
    private static string SelectText(ReadingSection section,string mode)=>mode switch
    {
        "Νέα ελληνικά"=>section.Modern,
        "English"=>section.English,
        _=>section.Ancient
    };
    private static string Label(ReadingSection s,int i)=>string.IsNullOrWhiteSpace(s.Label)?$"Ενότητα {i+1}":s.Label;
    private static TextBlock Text(string text,double size=10.6,bool bold=false,Brush? color=null)
    {
        return new TextBlock {
            Text=text, FontFamily=new FontFamily("Georgia"),FontSize=size*Pt,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=color??Ink,
            TextWrapping=TextWrapping.Wrap,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
            LineHeight=size*Pt*1.42,TextAlignment=TextAlignment.Left
        };
    }
    private static double MeasureBody(string content,double width)
    {
        if(string.IsNullOrEmpty(content))return 0;
        var tb=Text(content);
        tb.Measure(new Size(width,double.PositiveInfinity));
        return tb.DesiredSize.Height;
    }
    private static List<string> PaginateText(string text,double width,double availableHeight)
    {
        text=(text??"").Replace("\r\n","\n").Trim();
        if(text.Length==0)return [];
        var chunks=new List<string>();int offset=0;
        while(offset<text.Length)
        {
            var remaining=text[offset..];
            if(MeasureBody(remaining,width)<=availableHeight){chunks.Add(remaining);break;}
            int low=1,high=remaining.Length,best=0;
            while(low<=high)
            {
                int mid=(low+high)/2;
                if(MeasureBody(remaining[..mid],width)<=availableHeight){best=mid;low=mid+1;}
                else high=mid-1;
            }
            if(best<=0)throw new InvalidOperationException("Ανεπαρκής χώρος Α5 για κείμενο.");
            int boundary=best;
            while(boundary>best/2 && !char.IsWhiteSpace(remaining[boundary-1]))boundary--;
            if(boundary<best/2)boundary=best;
            string chunk=remaining[..boundary].TrimEnd();
            if(chunk.Length==0)throw new InvalidOperationException("Μη έγκυρη διάσπαση σελίδας.");
            chunks.Add(chunk);offset+=boundary;
            while(offset<text.Length && char.IsWhiteSpace(text[offset]))offset++;
        }
        return chunks;
    }
    private static (double left,double bodyWidth) InnerMargins(int pageNumber)
    {
        // Recto (odd): binding gutter on left; verso (even): gutter on right.
        bool verso=pageNumber%2==0;
        double left=Mm(verso?14:19),right=Mm(verso?19:14);
        return (left,Width-left-right);
    }
    private static FixedPage MakePage() => new FixedPage{Width=Width,Height=Height,Background=Paper};
    private static void At(FixedPage page,UIElement element,double x,double y)
    {
        FixedPage.SetLeft(element,x);FixedPage.SetTop(element,y);page.Children.Add(element);
    }
    private static void Add(FixedDocument doc,FixedPage page)
    {
        var content=new PageContent();((IAddChild)content).AddChild(page);doc.Pages.Add(content);
    }
    private static void FillRule(FixedPage p,double x,double y,double width)
    {
        var line=new Border{Width=width,Height=0.7,Background=Rule};At(p,line,x,y);
    }
    private static void AddBlank(FixedDocument doc)
    {
        Add(doc,MakePage());
    }
    private static void AddLeaf(FixedDocument doc,WorkRecord work,string label,string content,int continuation=0)
    {
        int number=doc.Pages.Count+1;
        var page=MakePage();var (left,bodyWidth)=InnerMargins(number);
        string author=GreekTypography.UpperTitle(work.AuthorName);
        string title=GreekTypography.UpperTitle(work.Title);
        var running=Text(author+"  |  "+title,8.5,true,SoftInk);
        running.Width=Width-Mm(38);running.Height=Mm(8);running.TextAlignment=TextAlignment.Center;running.TextTrimming=TextTrimming.CharacterEllipsis;
        At(page,running,Mm(19),Mm(12));FillRule(page,left,Mm(21),bodyWidth);
        // The chapter heading appears ONCE, at the start of the chapter.
        // Continuation pages have running book heads and page numbers only.
        if(continuation==0)
        {
            var sectionHeading=Text(GreekTypography.UpperTitle(label),11.4,true);
            sectionHeading.Width=bodyWidth;
            var headingBox=new Viewbox{Width=bodyWidth,Height=Mm(9),Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=sectionHeading,HorizontalAlignment=HorizontalAlignment.Left};
            At(page,headingBox,left,Mm(27));
        }
        var body=Text(content);body.Width=bodyWidth;
        At(page,body,left,continuation==0?Mm(37):Mm(28));
        FillRule(page,left,Height-Mm(18),bodyWidth);
        var footer=Text(number.ToString(Greek),8.5,false,SoftInk);
        footer.Width=Width-Mm(38);footer.TextAlignment=TextAlignment.Center;
        At(page,footer,Mm(19),Height-Mm(15));
        Add(doc,page);
    }
    private static void AddPageText(FixedDocument document,WorkRecord work,string label,string text)
    {
        var (left,width)=InnerMargins(document.Pages.Count+1);
        foreach(var (chunk,index) in PaginateText(text,width,Mm(148)).Select((v,i)=>(v,i)))
            AddLeaf(document,work,label,chunk,index);
    }
    private static void AddCover(FixedDocument doc,WorkRecord work)
    {
        var page=MakePage();
        At(page,new BookCoverView {DataContext=work,Width=Width,Height=Height},0,0);
        Add(doc,page);
    }
    private static void AddBackcover(FixedDocument doc,WorkRecord work,BookDetail detail)
    {
        // Same navy-and-gold, A5-ratio user-control as the reader; not a white sheet.
        var page=MakePage();
        At(page,new BookBackcoverView {
           Width=Width, Height=Height, DataContext=new BackcoverPrintData(work,detail)
        },0,0);
        Add(doc,page);
    }
    private static Dictionary<int,TextBlock> AddContents(
        FixedDocument doc,WorkRecord work,List<(int index,ReadingSection section)> sections,
        Dictionary<int,int> actualPages,Action<int>? navigate)
    {
        var entries=new Dictionary<int,TextBlock>();
        if(sections.Count==0)return entries;
        FixedPage? page=null;
        double x=0,width=0,y=0;
        void StartPage()
        {
            int number=doc.Pages.Count+1;
            page=MakePage(); (x,width)=InnerMargins(number);
            var heading=Text("ΠΕΡΙΕΧΟΜΕΝΑ",14,true);heading.Width=width;
            heading.TextAlignment=TextAlignment.Center;
            At(page!,heading,x,Mm(22));FillRule(page!,x,Mm(34),width);
            var footer=Text(number.ToString(Greek),8.5,false,SoftInk);
            footer.Width=Width-Mm(38);footer.TextAlignment=TextAlignment.Center;
            At(page!,footer,Mm(19),Height-Mm(15));
            Add(doc,page!);y=Mm(41);
        }
        StartPage();
        foreach(var (index,section) in sections)
        {
            string label=GreekTypography.UpperTitle(Label(section,index));
            var textLabel=Text(label,9.2);
            textLabel.Width=width-Mm(16);
            textLabel.Measure(new Size(width-Mm(16),double.PositiveInfinity));
            var height=Math.Max(Mm(7),textLabel.DesiredSize.Height+Mm(2));
            if(y+height>Height-Mm(24))StartPage();
            var pageNumber=Text("…",9.2,true);
            pageNumber.TextAlignment=TextAlignment.Right;
            pageNumber.Width=Mm(13);
            var row=new Grid {Width=width,Height=height,Background=Brushes.Transparent};
            row.Children.Add(textLabel);
            row.Children.Add(pageNumber);
            textLabel.HorizontalAlignment=HorizontalAlignment.Left;
            textLabel.VerticalAlignment=VerticalAlignment.Top;
            pageNumber.HorizontalAlignment=HorizontalAlignment.Right;
            pageNumber.VerticalAlignment=VerticalAlignment.Top;
            // A WPF DocumentViewer uses these click targets to jump to a real page;
            // printed/driver PDFs display the real page number as ordinary text.
            var button=new Button {Content=row,Width=width,Height=height,Padding=new Thickness(0),
              BorderThickness=new Thickness(0),Background=Brushes.Transparent,Cursor=Cursors.Hand,
              HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center,
              Focusable=false};
            int captured=index;
            button.Click+=(_,_)=>{if(actualPages.TryGetValue(captured,out var target))navigate?.Invoke(target);};
            At(page!,button,x,y);entries[index]=pageNumber;y+=height;
        }
        return entries;
    }
    public static FixedDocument Build(WorkRecord work,BookDetail detail,string mode,Action<int>? navigate=null)
    {
        var document=new FixedDocument();document.DocumentPaginator.PageSize=new Size(Width,Height);
        AddCover(document,work);
        var title=MakePage();
        var titlePanel=new StackPanel{Width=Width-Mm(38)};
        if(work.SeriesSeal!=null)titlePanel.Children.Add(new Image{Source=work.SeriesSeal,Width=Mm(24),Height=Mm(24),Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,Mm(10))});
        void TitleLine(string value,double size,double bottom)
        {
            var line=Text(value,size,true);line.TextAlignment=TextAlignment.Center;line.Margin=new Thickness(0,0,0,Mm(bottom));titlePanel.Children.Add(line);
        }
        TitleLine("ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ",17,10);
        TitleLine(GreekTypography.UpperTitle(work.AuthorName),14,6);
        TitleLine(GreekTypography.UpperTitle(work.Title),20,10);
        TitleLine(GreekTypography.UpperTitle(mode),10,4);
        var titleBox=new Viewbox{Width=Width-Mm(38),Height=Mm(145),Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=titlePanel};
        At(title,titleBox,Mm(19),Mm(30));Add(document,title);
        var sections=detail.Sections.Select((section,index)=>(section,index))
          .Where(x=>IsParallel(mode)
              ? !string.IsNullOrWhiteSpace(x.section.Ancient)&&!string.IsNullOrWhiteSpace(Translation(x.section,mode))
              : !string.IsNullOrWhiteSpace(SelectText(x.section,mode)))
          .ToList();
        if(sections.Count==0)throw new InvalidOperationException("Δεν υπάρχει κείμενο για την επιλεγμένη γλώσσα. Δεν δημιουργήθηκε κενή εξαγωγή.");
        var coverage=Text($"Διαθέσιμες ενότητες στην παρούσα έκδοση: {sections.Count}/{detail.Sections.Count}",8.5,false,SoftInk);coverage.Width=Width-Mm(38);coverage.TextAlignment=TextAlignment.Center;
        At(title,coverage,Mm(19),Mm(183));
        if(!string.IsNullOrWhiteSpace(detail.EditorialNote))AddPageText(document,work,"ΕΚΔΟΤΙΚΗ ΕΙΣΑΓΩΓΗ",detail.EditorialNote);
        var sectionPages=new Dictionary<int,int>();
        var tocPageText=AddContents(document,work,sections.Select(x=>(x.index,x.section)).ToList(),sectionPages,navigate);
        if(IsParallel(mode))
        {
            // The first original leaf must be a physical verso (even numbered) page.
            if((document.Pages.Count+1)%2!=0)AddBlank(document);
            foreach(var (section,index) in sections)
            {
                var label=Label(section,index);
                if((document.Pages.Count+1)%2!=0)AddBlank(document);
                sectionPages[index]=document.Pages.Count+1;
                var (_,leafWidth)=InnerMargins(2);
                var leftPages=PaginateText(section.Ancient,leafWidth,Mm(148));
                string targetText=Translation(section,mode);
                if(!string.IsNullOrWhiteSpace(section.Explanation))
                    targetText+="\n\nΣΗΜΕΙΩΣΕΙΣ – ΕΠΕΞΗΓΗΣΕΙΣ\n"+section.Explanation;
                var rightPages=PaginateText(targetText,leafWidth,Mm(148));
                for(int i=0;i<Math.Max(leftPages.Count,rightPages.Count);i++)
                {
                    if((document.Pages.Count+1)%2!=0)AddBlank(document);
                    AddLeaf(document,work,label,i<leftPages.Count?leftPages[i]:"",i);
                    AddLeaf(document,work,IsEnglish(mode)?"ENGLISH":"ΝΕΑ ΕΛΛΗΝΙΚΑ",i<rightPages.Count?rightPages[i]:"",i);
                }
            }
        }
        else
        {
            foreach(var (section,index) in sections)
            {
                var body=SelectText(section,mode);
                if(!string.IsNullOrWhiteSpace(section.Explanation))body+="\n\nΣΗΜΕΙΩΣΕΙΣ – ΕΠΕΞΗΓΗΣΕΙΣ\n"+section.Explanation;
                sectionPages[index]=document.Pages.Count+1;
                AddPageText(document,work,Label(section,index),body);
            }
        }
        AddBackcover(document,work,detail);
        foreach(var pair in tocPageText)
           pair.Value.Text=sectionPages.TryGetValue(pair.Key,out int page)?page.ToString(Greek):"–";
        return document;
    }
}