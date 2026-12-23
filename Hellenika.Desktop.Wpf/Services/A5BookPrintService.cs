using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.TextFormatting;
using System.Windows.Threading;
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
    // Metadata belongs to the same physical page plan used by preview, print and exports.
    internal sealed record LeafInfo(string Label,string Body,int Continuation,int? SectionIndex,bool IsTranslation);
    internal sealed record TocTarget(int SectionIndex,int PageNumber);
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
    private static string Translation(ReadingSection section,string mode)=>IsEnglish(mode)?section.EnglishForEdition:section.ModernForEdition;
    private static string SelectText(ReadingSection section,string mode)=>mode switch
    {
        "Νέα ελληνικά"=>section.ModernForEdition,
        "English"=>section.EnglishForEdition,
        _=>section.AncientForEdition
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
    private static TextBlock Body(string text,ReaderTypography type,string language)=>new(){Text=text,FontFamily=new FontFamily(type.Font),FontSize=type.Dip,Foreground=Ink,TextWrapping=TextWrapping.Wrap,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,LineHeight=type.Dip*1.42,TextAlignment=type.Alignment,IsHyphenationEnabled=type.Hyphenation,Language=ReaderTypography.Language(language)};
    private static double MeasureBody(string content,double width,ReaderTypography type,string language)
    {
        if(string.IsNullOrEmpty(content))return 0;
        var tb=Body(content,type,language);
        tb.Measure(new Size(width,double.PositiveInfinity));
        return tb.DesiredSize.Height;
    }
    /// <summary>Splits a text into page-sized pieces, one at a time, so that the cost of a page
    /// does not grow with the length of the section.</summary>
    private static IEnumerable<string> PaginateText(string text,double width,double availableHeight,ReaderTypography type,string language)
    {
        text=(text??"").Replace("\r\n","\n").Trim();
        using var lines=new LineBreaker(text,width);
        int offset=0;
        while(offset<text.Length)
        {
            // Usual case: the text formatter says where the first line that does not fit begins,
            // and one layout of that piece confirms it.
            int length=type==ReaderTypography.Default?lines.Fitting(offset,availableHeight):SearchLength(text,offset,width,availableHeight,type,language);
            string chunk=text.Substring(offset,length).TrimEnd();
            if(chunk.Length==0||MeasureBody(chunk,width,type,language)>availableHeight)
            {
                length=SearchLength(text,offset,width,availableHeight,type,language);
                chunk=text.Substring(offset,length).TrimEnd();
                if(chunk.Length==0)throw new InvalidOperationException("Μη έγκυρη διάσπαση σελίδας.");
            }
            yield return chunk;
            offset+=length;
            while(offset<text.Length && char.IsWhiteSpace(text[offset]))offset++;
        }
    }
    /// <summary>Fallback: search for the longest piece that fits, measuring only a window slightly larger than a page.</summary>
    private static int SearchLength(string text,int offset,double width,double availableHeight,ReaderTypography type,string language)
    {
        int left=text.Length-offset,fits=0,probe=Math.Min(left,2048);
        while(MeasureBody(text.Substring(offset,probe),width,type,language)<=availableHeight)
        {
            if(probe==left)return left;
            fits=probe;probe=Math.Min(left,probe*2);
        }
        int low=fits+1,high=probe-1,best=fits;
        while(low<=high)
        {
            int mid=(low+high)/2;
            if(MeasureBody(text.Substring(offset,mid),width,type,language)<=availableHeight){best=mid;low=mid+1;}
            else high=mid-1;
        }
        if(best<=0)throw new InvalidOperationException("Ανεπαρκής χώρος Α5 για κείμενο.");
        int boundary=best;
        while(boundary>best/2 && !char.IsWhiteSpace(text[offset+boundary-1]))boundary--;
        int chosen=boundary<best/2?best:boundary;
        // Do not separate a base letter from combining polytonic marks or a surrogate pair.
        while(chosen>0&&offset+chosen<text.Length)
        {
            char next=text[offset+chosen];
            var category=CharUnicodeInfo.GetUnicodeCategory(next);
            if(!char.IsLowSurrogate(next)&&category is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark))break;
            chosen--;
        }
        if(chosen==0)throw new InvalidOperationException("Μη έγκυρο όριο σελιδοποίησης Unicode.");
        return chosen;
    }
    /// <summary>Breaks lines with the same fonts, width and line height as the page's TextBlock.</summary>
    private sealed class LineBreaker(string text,double width):TextSource,IDisposable
    {
        private const double Size=10.6*Pt;
        private readonly TextFormatter _formatter=TextFormatter.Create();
        private readonly Style _style=new();
        public void Dispose()=>_formatter.Dispose();
        public int Fitting(int offset,double availableHeight)
        {
            int lines=(int)Math.Floor((availableHeight+0.01)/(Size*1.42)),position=offset;
            for(int i=0;i<lines&&position<text.Length;i++)
            {
                using var line=_formatter.FormatLine(this,position,width,_style.Paragraph,null);
                position+=line.Length;
            }
            return Math.Min(position,text.Length)-offset;
        }
        public override TextRun GetTextRun(int index)
        {
            if(index>=text.Length)return new TextEndOfParagraph(1);
            if(text[index]=='\n')return new TextEndOfLine(1);
            int window=Math.Min(512,text.Length-index);
            int end=text.IndexOf('\n',index,window);
            return new TextCharacters(text,index,end<0?window:end-index,_style.Run);
        }
        public override TextSpan<CultureSpecificCharacterBufferRange> GetPrecedingText(int limit)=>
            new(0,new CultureSpecificCharacterBufferRange(CultureInfo.InvariantCulture,new CharacterBufferRange(string.Empty,0,0)));
        public override int GetTextEffectCharacterIndexFromTextSourceCharacterIndex(int index)=>index;
        private sealed class Style
        {
            public TextRunProperties Run {get;}=new RunStyle();
            public TextParagraphProperties Paragraph {get;}
            public Style(){Paragraph=new ParagraphStyle(Run);}
        }
        private sealed class RunStyle:TextRunProperties
        {
            public override Typeface Typeface {get;}=new(new FontFamily("Georgia"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
            public override double FontRenderingEmSize=>Size;
            public override double FontHintingEmSize=>Size;
            public override TextDecorationCollection? TextDecorations=>null;
            public override Brush ForegroundBrush=>Ink;
            public override Brush? BackgroundBrush=>null;
            public override CultureInfo CultureInfo {get;}=CultureInfo.GetCultureInfo("en-US");
            public override TextEffectCollection? TextEffects=>null;
        }
        private sealed class ParagraphStyle(TextRunProperties run):TextParagraphProperties
        {
            public override FlowDirection FlowDirection=>FlowDirection.LeftToRight;
            public override TextAlignment TextAlignment=>TextAlignment.Left;
            public override double LineHeight=>Size*1.42;
            public override bool FirstLineInParagraph=>false;
            public override TextRunProperties DefaultTextRunProperties=>run;
            public override TextWrapping TextWrapping=>TextWrapping.Wrap;
            public override TextMarkerProperties? TextMarkerProperties=>null;
            public override double Indent=>0;
        }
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
        var blank=MakePage();blank.Tag="blank";Add(doc,blank);
    }
    private static void AddLeaf(FixedDocument doc,WorkRecord work,string label,string content,ReaderTypography type,string language,int continuation=0,int? sectionIndex=null,bool isTranslation=false)
    {
        int number=doc.Pages.Count+1;
        var page=MakePage();page.Tag=new LeafInfo(label,content,continuation,sectionIndex,isTranslation);var (left,bodyWidth)=InnerMargins(number);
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
        var body=Body(content,type,language);body.Width=bodyWidth;
        At(page,body,left,continuation==0?Mm(37):Mm(28));
        FillRule(page,left,Height-Mm(18),bodyWidth);
        var footer=Text(number.ToString(Greek),8.5,false,SoftInk);
        footer.Width=Width-Mm(38);footer.TextAlignment=TextAlignment.Center;
        At(page,footer,Mm(19),Height-Mm(15));
        Add(doc,page);
    }
    private static IEnumerable<int> AddPageText(FixedDocument document,WorkRecord work,string label,string text,ReaderTypography type,string language,int? sectionIndex=null)
    {
        var (_,width)=InnerMargins(document.Pages.Count+1);
        int index=0;
        foreach(var chunk in PaginateText(text,width,Mm(148),type,language))
        {
            AddLeaf(document,work,label,chunk,type,language,index++,sectionIndex);
            yield return document.Pages.Count;
        }
    }
    private static void AddCover(FixedDocument doc,WorkRecord work)
    {
        var page=MakePage();page.Tag="cover";
        var face=new BookCoverView {DataContext=work,Width=Width,Height=Height};
        SeriesCoverGuard.Validate(face);
        At(page,face,0,0);
        Add(doc,page);
    }
    private static void AddBackcover(FixedDocument doc,WorkRecord work,BookDetail detail)
    {
        // The R4 back face is the same control used in the reader.
        var page=MakePage();page.Tag="backcover";
        var face=new BookBackcoverView {
           Width=Width, Height=Height, DataContext=new BackcoverPrintData(work,detail)
        };
        SeriesCoverGuard.Validate(face);
        At(page,face,0,0);
        Add(doc,page);
    }
    private static IEnumerable<int> AddContents(
        FixedDocument doc,WorkRecord work,List<(int index,ReadingSection section)> sections,
        Dictionary<int,int> actualPages,Action<int>? navigate,Dictionary<int,(TextBlock Number,Button Button)> entries)
    {
        if(sections.Count==0)yield break;
        FixedPage? page=null;
        double x=0,width=0,y=0;
        void StartPage()
        {
            int number=doc.Pages.Count+1;
            page=MakePage();page.Tag="toc"; (x,width)=InnerMargins(number);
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
            At(page!,button,x,y);entries[index]=(pageNumber,button);y+=height;
            yield return doc.Pages.Count;
        }
    }
    public static FixedDocument Build(WorkRecord work,BookDetail detail,string mode,Action<int>? navigate=null,ReaderTypography? typography=null)
    {
        var document=NewDocument();
        foreach(var _ in Compose(document,work,detail,mode,navigate,typography??ReaderTypography.Default)){}
        return document;
    }
    /// <summary>The same book, built on the UI thread in slices short enough to keep the window responsive.
    /// <paramref name="progress"/> receives the fraction of sections done and the pages so far.</summary>
    public static async Task<FixedDocument> BuildAsync(WorkRecord work,BookDetail detail,string mode,Action<int>? navigate,
        Action<double,int>? progress,CancellationToken cancel,ReaderTypography? typography=null)
    {
        cancel.ThrowIfCancellationRequested();
        var document=NewDocument();
        var slice=System.Diagnostics.Stopwatch.StartNew();
        foreach(var done in Compose(document,work,detail,mode,navigate,typography??ReaderTypography.Default))
        {
            if(slice.ElapsedMilliseconds<50)continue;
            progress?.Invoke(done,document.Pages.Count);
            await Dispatcher.Yield(DispatcherPriority.Background);
            cancel.ThrowIfCancellationRequested();
            slice.Restart();
        }
        cancel.ThrowIfCancellationRequested();
        return document;
    }
    private static FixedDocument NewDocument()
    {
        var document=new FixedDocument();document.DocumentPaginator.PageSize=new Size(Width,Height);
        return document;
    }
    private static IEnumerable<double> Compose(FixedDocument document,WorkRecord work,BookDetail detail,string mode,Action<int>? navigate,ReaderTypography type)
    {
        ReadingExportService.RequireSupportedMode(mode);
        string language=IsEnglish(mode)?"en":mode=="Νέα ελληνικά"?"el":"grc";
        AddCover(document,work);
        var title=MakePage();title.Tag="title";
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
        if(!string.IsNullOrWhiteSpace(detail.EditorialNote))
            foreach(var _ in AddPageText(document,work,"ΕΚΔΟΤΙΚΗ ΕΙΣΑΓΩΓΗ",detail.EditorialNote,type,"el"))yield return 0;
        var sectionPages=new Dictionary<int,int>();
        var tocPageText=new Dictionary<int,(TextBlock Number,Button Button)>();
        foreach(var _ in AddContents(document,work,sections.Select(x=>(x.index,x.section)).ToList(),sectionPages,navigate,tocPageText))yield return 0;
        int completed=0;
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
                var leftPages=new List<string>();
                foreach(var chunk in PaginateText(section.AncientForEdition,leafWidth,Mm(148),type,"grc")){leftPages.Add(chunk);yield return (double)completed/sections.Count;}
                string targetText=Translation(section,mode);
                if(!string.IsNullOrWhiteSpace(section.EditionExplanation))
                    targetText+="\n\nΣΗΜΕΙΩΣΕΙΣ – ΕΠΕΞΗΓΗΣΕΙΣ\n"+section.EditionExplanation;
                var rightPages=new List<string>();
                foreach(var chunk in PaginateText(targetText,leafWidth,Mm(148),type,IsEnglish(mode)?"en":"el")){rightPages.Add(chunk);yield return (double)completed/sections.Count;}
                for(int i=0;i<Math.Max(leftPages.Count,rightPages.Count);i++)
                {
                    if((document.Pages.Count+1)%2!=0)AddBlank(document);
                    AddLeaf(document,work,label,i<leftPages.Count?leftPages[i]:"",type,"grc",i,index);
                    AddLeaf(document,work,IsEnglish(mode)?"ENGLISH":"ΝΕΑ ΕΛΛΗΝΙΚΑ",i<rightPages.Count?rightPages[i]:"",type,IsEnglish(mode)?"en":"el",i,index,true);
                    yield return (double)completed/sections.Count;
                }
                completed++;
            }
        }
        else
        {
            foreach(var (section,index) in sections)
            {
                var body=SelectText(section,mode);
                if(!string.IsNullOrWhiteSpace(section.EditionExplanation))body+="\n\nΣΗΜΕΙΩΣΕΙΣ – ΕΠΕΞΗΓΗΣΕΙΣ\n"+section.EditionExplanation;
                sectionPages[index]=document.Pages.Count+1;
                foreach(var _ in AddPageText(document,work,Label(section,index),body,type,language,index))yield return (double)completed/sections.Count;
                completed++;
            }
        }
        var credits=detail.SourcesText(mode);
        if(credits.Length>0)
            foreach(var _ in AddPageText(document,work,BookDetail.SourcesHeading,credits,type,"el"))yield return 1;
        var bibliography=SourceBibliography.EditionAppendix(work.Id,sections.Select(x=>x.section));
        if(bibliography.Length>0)
            foreach(var _ in AddPageText(document,work,SourceBibliography.EditionAppendixHeading,string.Join("\n\n",bibliography),type,"el"))yield return 1;
        AddBackcover(document,work,detail);
        foreach(var pair in tocPageText)
        {
            if(!sectionPages.TryGetValue(pair.Key,out int page))
                throw new InvalidOperationException("Missing physical TOC destination.");
            pair.Value.Number.Text=page.ToString(Greek);
            pair.Value.Button.Tag=new TocTarget(pair.Key,page);
        }
        yield return 1;
    }
}