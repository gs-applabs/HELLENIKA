using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Production-only edition audit: every actual face rendered and
/// independently inspectable final-format samples. No corpus mutation.</summary>
internal static class EditorialAudit
{
    private static readonly string[] Modes=["Αρχαίο","Νέα ελληνικά","English","Παράλληλα · Νέα ελληνικά","Παράλληλα · English"];
    private sealed record FaceResult(int width,int height,int colors,double opaqueFraction,double minimumDynamicFontPt,bool outsidePage);
    private sealed record CoverBookResult(string workId,string title,int volume,bool frontRendered,bool backRendered,bool hasSynopsis,string? error);
    private sealed record AuthorCoverResult(string authorId,string author,int works,int volumes,int renderedPairs,int missingSynopsis,int failures,string status,CoverBookResult[] books);
    private sealed record SampleResult(string name,string workId,string mode,int pages,int[] tocTargets,string probe,string pdf,string docx,string epub,string html);
    private static IEnumerable<DependencyObject> Visuals(DependencyObject node)
    {
        yield return node;
        if(node is UIElement e&&e.Visibility!=Visibility.Visible)yield break;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var child in Visuals(VisualTreeHelper.GetChild(node,i)))yield return child;
    }
    private static FaceResult CheckFace(FrameworkElement view,IReadOnlyCollection<string> dynamicText,string? previewPath=null)
    {
        var bitmap=CoverArtworkExport.RenderBitmap(view,96);
        int stride=bitmap.PixelWidth*4;
        byte[] pixels=new byte[stride*bitmap.PixelHeight];
        bitmap.CopyPixels(pixels,stride,0);
        int opaque=0,count=0;
        var colors=new HashSet<uint>();
        for(int y=0;y<bitmap.PixelHeight;y+=5)
        for(int x=0;x<bitmap.PixelWidth;x+=5)
        {
            int offset=y*stride+x*4;
            if(pixels[offset+3]>=240)opaque++;
            colors.Add(BitConverter.ToUInt32(pixels,offset));count++;
        }
        double min=double.PositiveInfinity;bool outside=false;
        foreach(var block in Visuals(view).OfType<TextBlock>())
        {
            if(block.Visibility!=Visibility.Visible||!dynamicText.Contains(block.Text)||block.RenderSize.Height<=0)continue;
            var bounds=block.TransformToAncestor(view).TransformBounds(new Rect(new Point(),block.RenderSize));
            min=Math.Min(min,block.FontSize*72/96*bounds.Height/block.RenderSize.Height);
            if(bounds.Left< -1||bounds.Top< -1||bounds.Right>view.Width+1||bounds.Bottom>view.Height+1)outside=true;
        }
        double fraction=(double)opaque/count;
        if(bitmap.PixelWidth!=(int)Math.Ceiling(A5BookPrintService.Width)||bitmap.PixelHeight!=(int)Math.Ceiling(A5BookPrintService.Height)||
           colors.Count<8||fraction<0.97)throw new InvalidDataException("Blank, transparent or wrongly sized cover.");
        if(previewPath!=null)
        {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream=File.Create(previewPath);encoder.Save(stream);
        }
        return new FaceResult(bitmap.PixelWidth,bitmap.PixelHeight,colors.Count,fraction,double.IsFinite(min)?min:0,outside);
    }
    private static string Csv(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
    private static string Num(double n)=>n.ToString("0.####",CultureInfo.InvariantCulture);
    private static string Normalize(string s)=>string.Concat(s.Where(c=>!char.IsWhiteSpace(c)));
    private static string Chosen(ReadingSection s,string mode)=>mode switch
    {
        "Νέα ελληνικά"=>s.ModernForEdition,
        "English"=>s.EnglishForEdition,
        _=>s.Ancient
    };
    private static SampleResult Sample(string folder,string name,WorkRecord work,BookDetail detail,string mode)
    {
        var plan=A5BookPrintService.Build(work,detail,mode);
        var targets=new List<int>();
        bool parallel=mode.StartsWith("Παράλληλα",StringComparison.Ordinal);
        bool english=mode.Contains("English",StringComparison.Ordinal);
        var originals=new Dictionary<int,List<string>>();
        var translations=new Dictionary<int,List<string>>();
        for(int n=0;n<plan.Pages.Count;n++)
        {
            var page=plan.Pages[n].Child;
            foreach(var button in page.Children.OfType<Button>())
            {
                if(button.Tag is not A5BookPrintService.TocTarget t)continue;
                if(t.PageNumber<=n+1||t.PageNumber>=plan.Pages.Count)
                    throw new InvalidDataException("TOC points outside the body.");
                if(plan.Pages[t.PageNumber-1].Child.Tag is not A5BookPrintService.LeafInfo leaf||
                   leaf.SectionIndex!=t.SectionIndex||leaf.IsTranslation||leaf.Continuation!=0)
                    throw new InvalidDataException("TOC points to the wrong chapter.");
                targets.Add(t.PageNumber);
            }
            if(page.Tag is not A5BookPrintService.LeafInfo info||info.SectionIndex is not int index)continue;
            if(parallel&&(n+1)%2!=(info.IsTranslation?1:0))
                throw new InvalidDataException("Wrong physical language parity.");
            var dictionary=info.IsTranslation?translations:originals;
            if(!dictionary.TryGetValue(index,out var list))dictionary[index]=list=[];
            list.Add(info.Body);
        }
        foreach(var pair in originals)
        {
            var section=detail.Sections[pair.Key];
            var expected=Chosen(section,mode);
            if(!parallel&&!string.IsNullOrWhiteSpace(section.Explanation))
                expected+="\n\nΣΗΜΕΙΩΣΕΙΣ – ΕΠΕΞΗΓΗΣΕΙΣ\n"+section.Explanation;
            if(Normalize(string.Concat(pair.Value))!=Normalize(expected))
                throw new InvalidDataException("Shared page plan lost source text.");
            if(parallel)
            {
                var target=english?section.EnglishForEdition:section.ModernForEdition;
                if(!string.IsNullOrWhiteSpace(section.Explanation))
                    target+="\n\nΣΗΜΕΙΩΣΕΙΣ – ΕΠΕΞΗΓΗΣΕΙΣ\n"+section.Explanation;
                if(!translations.TryGetValue(pair.Key,out var leaves)||Normalize(string.Concat(leaves))!=Normalize(target))
                    throw new InvalidDataException("Shared page plan lost translation text.");
            }
        }
        if(targets.Count!=originals.Count||targets.Count==0)
            throw new InvalidDataException("Incomplete physical TOC.");
        string pdf=name+".pdf",docx=name+".docx",epub=name+".epub",html=name+".html";
        DirectPdfExport.Save(plan,work.Title,Path.Combine(folder,pdf));
        ReadingExportService.Save(work,detail,mode,Path.Combine(folder,docx));
        ReadingExportService.Save(work,detail,mode,Path.Combine(folder,epub));
        ReadingExportService.Save(work,detail,mode,Path.Combine(folder,html));
        var probe=Chosen(detail.Sections[originals.Keys.First()],mode).Trim();
        if(probe.Length>50)probe=probe[..50];
        return new SampleResult(name,work.Id,mode,plan.Pages.Count,targets.ToArray(),probe,pdf,docx,epub,html);
    }
    // Audit generated faces, not legacy artwork files. Group by stable author ID,
    // including all volume editions before the next author; preserve incomplete status.
    private static void AuditAuthors(LibraryRepository repository,string output)
    {
        var authors=repository.Works.GroupBy(w=>w.AuthorId)
            .OrderBy(g=>GreekAlphabet.Key(g.First().AuthorName),StringComparer.Ordinal)
            .ThenBy(g=>g.Key,StringComparer.Ordinal).ToArray();
        var results=new List<AuthorCoverResult>();
        string directory=Path.Combine(output,"author-covers");
        Directory.CreateDirectory(directory);
        string SafeId(string value)
        {
            if(string.IsNullOrWhiteSpace(value)||value.Any(ch=>!char.IsAsciiLetterOrDigit(ch)&&ch!='-'&&ch!='_'))
                throw new InvalidDataException("Unsafe catalogue identifier.");
            return value;
        }
        foreach(var author in authors)
        {
            var books=new List<CoverBookResult>();
            var ordered=author.OrderBy(w=>GreekAlphabet.Key(w.Title),StringComparer.Ordinal).ThenBy(w=>w.Id,StringComparer.Ordinal).ToArray();
            string folder=Path.Combine(directory,SafeId(author.Key));
            Directory.CreateDirectory(folder);
            void Capture(WorkRecord work,BookDetail detail,int volume)
            {
                bool front=false,back=false;
                bool synopsis=detail.BackcoverParagraphs.Count==2&&detail.BackcoverParagraphs.All(p=>!string.IsNullOrWhiteSpace(p));
                string? error=null;
                try
                {
                    if(volume>0&&detail.Sections.Count==0)throw new InvalidDataException("Empty volume.");
                    string stem=Path.Combine(folder,SafeId(work.Id));
                    var texts=new[]{work.DisplayTitle,work.DisplayAuthor};
                    var f=CheckFace(new BookCoverView{DataContext=work},texts,stem+"-front.png");
                    front=true;
                    var b=CheckFace(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)},texts.Concat(detail.BackcoverParagraphs).ToArray(),stem+"-back.png");
                    back=true;
                    if(f.outsidePage||b.outsidePage||f.minimumDynamicFontPt<=0||b.minimumDynamicFontPt<=0)
                        throw new InvalidDataException("Invalid cover text bounds.");
                }
                catch(Exception ex){error=ex.GetType().Name+": "+ex.Message;}
                books.Add(new(work.Id,work.DisplayTitle,volume,front,back,synopsis,error));
            }
            foreach(var work in ordered)
            {
                try
                {
                    work.AuthorPortrait=repository.PortraitFor(work);
                    var detail=repository.ReadBook(work);
                    Capture(work,detail,0);
                    for(int volume=1;volume<=ThucydidesEditions.CountFor(work.Id);volume++)
                    {
                        try
                        {
                            var (edition,volumeDetail)=ThucydidesEditions.Create(work,detail,volume);
                            Capture(edition,volumeDetail,volume);
                        }
                        catch(Exception ex){books.Add(new(work.Id+"-"+volume,work.DisplayTitle,volume,false,false,false,ex.Message));}
                    }
                }
                catch(Exception ex)
                {
                    books.Add(new(work.Id,work.DisplayTitle,0,false,false,false,ex.Message));
                    for(int volume=1;volume<=ThucydidesEditions.CountFor(work.Id);volume++)
                        books.Add(new(work.Id+"-"+volume,work.DisplayTitle,volume,false,false,false,"Parent edition unavailable."));
                }
                finally{work.AuthorPortrait=null;work.SeriesSeal=null;work.CoverImage=null;}
            }
            int failures=books.Count(b=>b.error!=null||!b.frontRendered||!b.backRendered);
            int missing=books.Count(b=>!b.hasSynopsis);
            int expected=ordered.Length+ordered.Sum(w=>ThucydidesEditions.CountFor(w.Id));
            if(books.Count!=expected||books.Select(b=>b.workId).Distinct(StringComparer.Ordinal).Count()!=expected)
                throw new InvalidDataException("Author inventory mismatch: "+author.Key);
            var result=new AuthorCoverResult(author.Key,author.First().AuthorName,ordered.Length,expected-ordered.Length,
                books.Count(b=>b.frontRendered&&b.backRendered&&b.error==null),missing,failures,
                failures>0?"RENDER_FAILED":missing>0?"SYNOPSIS_PENDING":"RENDERED_REVIEW_PENDING",books.ToArray());
            results.Add(result);
            File.WriteAllText(Path.Combine(folder,"receipt.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine($"Cover author {result.authorId}: {result.renderedPairs}/{expected}; missing synopsis {missing}; {result.status}");
        }
        File.WriteAllText(Path.Combine(output,"author-cover-index.json"),JsonSerializer.Serialize(new{
            authors=results.Count,works=results.Sum(a=>a.works),volumes=results.Sum(a=>a.volumes),
            renderedPairs=results.Sum(a=>a.renderedPairs),missingSynopses=results.Sum(a=>a.missingSynopsis),
            failures=results.Sum(a=>a.failures),scope="96 DPI native WPF front/back captures; visual and editorial approval remain separate.",results
        },new JsonSerializerOptions{WriteIndented=true}));
        if(results.Any(a=>a.failures>0))throw new InvalidDataException("Author cover render failures; inspect author-cover-index.json.");
    }

    internal static void Run(string output)
    {
        if(!OverlayResources.IsAvailable)throw new InvalidDataException("Production corpus required.");
        Directory.CreateDirectory(output);
        using var repository=new LibraryRepository(OverlayResources.OpenLibrary());
        if(repository.Works.Count!=4067||repository.Works.Any(w=>w.Id.StartsWith("ci-",StringComparison.Ordinal)))
            throw new InvalidDataException("Production catalogue required.");
        AuditAuthors(repository,output);
        int good=0,bad=0,small=0,missing=0;
        using(var csv=new StreamWriter(Path.Combine(output,"faces.csv"),false,new UTF8Encoding(true)))
        {
            csv.WriteLine("work_id,front_rendered,back_rendered,has_two_paragraphs,front_min_font_pt,back_min_font_pt,warning");
            foreach(var work in repository.Works.OrderBy(w=>GreekAlphabet.Key(w.AuthorName),StringComparer.Ordinal).ThenBy(w=>w.AuthorId,StringComparer.Ordinal).ThenBy(w=>GreekAlphabet.Key(w.Title),StringComparer.Ordinal).ThenBy(w=>w.Id,StringComparer.Ordinal))
            {
                bool front=false,back=false,synopsis=false;double minFront=0,minBack=0;
                var warnings=new List<string>();
                try
                {
                    // The shared embedded seal is validated by SeriesCoverGuard. Only a verified author portrait is optional.
                    work.AuthorPortrait=repository.PortraitFor(work);
                    var detail=repository.ReadBook(work);
                    synopsis=detail.BackcoverParagraphs.Count==2&&detail.BackcoverParagraphs.All(p=>!string.IsNullOrWhiteSpace(p));
                    if(!synopsis)missing++;
                    var dynamic=new[]{work.DisplayTitle,work.DisplayAuthor};
                    var frontResult=CheckFace(new BookCoverView{DataContext=work},dynamic);
                    front=true;minFront=frontResult.minimumDynamicFontPt;
                    var backResult=CheckFace(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)},dynamic.Concat(detail.BackcoverParagraphs).ToArray());
                    back=true;minBack=backResult.minimumDynamicFontPt;
                    if(frontResult.outsidePage||backResult.outsidePage)throw new InvalidDataException("Dynamic text outside page bounds.");
                    if((minFront<=0||minBack<=0))throw new InvalidDataException("No visible dynamic title text.");
                    if((minFront<7||minBack<7)){small++;warnings.Add("DYNAMIC_FONT_BELOW_7PT_REVIEW");}
                    good++;
                }
                catch(Exception ex){bad++;warnings.Add(ex.GetType().Name+": "+ex.Message);}
                finally
                {
                    work.CoverImage=null;work.SeriesSeal=null;work.AuthorPortrait=null;
                }
                csv.WriteLine(string.Join(",",Csv(work.Id),front?"1":"0",back?"1":"0",synopsis?"1":"0",Num(minFront),Num(minBack),Csv(string.Join("; ",warnings))));
            }
        }
        var thucydides=repository.Works.Single(work=>work.Id=="dny-aa");
        thucydides.CoverImage=repository.CoverFor(thucydides);
        var thucydidesDetail=repository.ReadBook(thucydides);
        var thucydidesFaces=new List<object>();
        for(int volume=1;volume<=ThucydidesEditions.VolumeCount;volume++)
        {
            var (work,detail)=ThucydidesEditions.Create(thucydides,thucydidesDetail,volume);
            if(detail.Sections.Count==0||detail.BackcoverParagraphs.Count!=2||
               detail.BackcoverParagraphs.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Incomplete Thucydides edition: {work.Id}.");
            var front=CheckFace(new BookCoverView{DataContext=work},new[]{work.DisplayTitle,work.DisplayAuthor});
            var back=CheckFace(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)},new[]{work.DisplayTitle,work.DisplayAuthor}.Concat(detail.BackcoverParagraphs).ToArray());
            thucydidesFaces.Add(new { volume,workId=work.Id,sections=detail.Sections.Count,front,back });
        }
        File.WriteAllText(Path.Combine(output,"thucydides-faces.json"),
            JsonSerializer.Serialize(thucydidesFaces,new JsonSerializerOptions{WriteIndented=true}));

        var herodotus=repository.Works.Single(work=>work.Id=="elu-aa");
        herodotus.CoverImage=repository.CoverFor(herodotus);
        var herodotusDetail=repository.ReadBook(herodotus);
        int herodotusSections=0;
        for(int volume=1;volume<=ThucydidesEditions.CountFor(herodotus.Id);volume++)
        {
            var (work,detail)=ThucydidesEditions.Create(herodotus,herodotusDetail,volume);
            if(detail.Sections.Count==0||detail.BackcoverParagraphs.Count!=2||
               detail.BackcoverParagraphs.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Incomplete Herodotus edition: {work.Id}.");
            CheckFace(new BookCoverView{DataContext=work},new[]{work.DisplayTitle,work.DisplayAuthor});
            CheckFace(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)},new[]{work.DisplayTitle,work.DisplayAuthor}.Concat(detail.BackcoverParagraphs).ToArray());
            herodotusSections+=detail.Sections.Count;
        }
        if(herodotusSections!=herodotusDetail.Sections.Count)
            throw new InvalidDataException("Herodotus volume selection omitted sections.");

        var anabasis=repository.Works.Single(work=>work.Id=="ezq-am");
        anabasis.CoverImage=repository.CoverFor(anabasis);
        var anabasisDetail=repository.ReadBook(anabasis);
        int anabasisSections=0;
        var samples=new List<SampleResult>();
        for(int volume=1;volume<=ThucydidesEditions.CountFor(anabasis.Id);volume++)
        {
            var (work,detail)=ThucydidesEditions.Create(anabasis,anabasisDetail,volume);
            if(detail.Sections.Count==0||detail.BackcoverParagraphs.Count!=2||
               detail.BackcoverParagraphs.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Incomplete Anabasis edition: {work.Id}.");
            CheckFace(new BookCoverView{DataContext=work},new[]{work.DisplayTitle,work.DisplayAuthor});
            CheckFace(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)},new[]{work.DisplayTitle,work.DisplayAuthor}.Concat(detail.BackcoverParagraphs).ToArray());
            anabasisSections+=detail.Sections.Count;
            var sample=Sample(output,$"xenophon-anabasis-book-{volume}-grc",work,detail,Modes[0]);
            if(sample.tocTargets.Length!=detail.Sections.Count)
                throw new InvalidDataException($"Anabasis volume {volume} export omitted sections.");
            samples.Add(sample);
        }
        if(anabasisSections!=anabasisDetail.Sections.Count)
            throw new InvalidDataException("Anabasis volume selection omitted sections.");
        string[] herodotusVolumes=["i","ii","iii","iv","v","vi","vii","viii","ix"];
        for(int index=0;index<herodotusVolumes.Length;index++)
        {
            var (work,detail)=ThucydidesEditions.Create(herodotus,herodotusDetail,index+1);
            var sample=Sample(output,$"herodotus-book-{herodotusVolumes[index]}-grc",work,detail,Modes[0]);
            if(sample.tocTargets.Length!=detail.Sections.Count)
                throw new InvalidDataException($"Herodotus volume {index+1} export omitted sections.");
            samples.Add(sample);
        }
        foreach(var (volume,number) in new[]{(1,"i"),(2,"ii")})
        {
            var (work,detail)=ThucydidesEditions.Create(thucydides,thucydidesDetail,volume);
            if(detail.Sections.Any(section=>string.IsNullOrWhiteSpace(section.ModernForEdition)))
                throw new InvalidDataException($"Thucydides volume {volume} has missing Modern Greek sections.");

            var ancient=Sample(output,$"thucydides-book-{number}-grc",work,detail,Modes[0]);
            var modern=Sample(output,$"thucydides-book-{number}-el",work,detail,Modes[1]);
            if(ancient.tocTargets.Length!=detail.Sections.Count||modern.tocTargets.Length!=detail.Sections.Count)
                throw new InvalidDataException($"Thucydides volume {volume} export omitted sections.");
            samples.Add(ancient);
            samples.Add(modern);
        }
        foreach(var id in new[]{"qtk-aa","hzi-aa","ubo-aa","lcw-aa","lcw-ab","qta-aa","ezq-ag","ezq-ak","ffk-ap","ffk-am","ffk-at","ffk-ak","ffk-ar","ffk-bd","ffk-bb","ffk-ai","ffk-bg","ffk-bk","ffk-bn","ffk-al","ffk-ay","ffk-bo","ffk-ao","ffk-ba","ffk-an","ffk-aq","ffk-ac","ffk-ad","ffk-ae","ffk-af","ffk-aw","ffk-bl","ffk-be","ffk-aj","ffk-bh","ffk-ah","ffk-aa","ffk-ag","ffk-bj","ffk-bi","ffk-ax","ffk-bm","ffk-bf","ffk-bc","ffk-as","ojw-af","ojw-ac","jsi-aa","jsi-ab","iti-aa","iti-ab","fim-ab","czs-ac","dkc-aa","bmc-aa","big-ac","qok-ac","ojw-ab","apa-ac","pim-ab","hmg-aa","hmg-ab","eyc-aa","eyc-ab","cxk-aa","cxk-ab","dwa-ab","umi-al","tqa-ai","tqa-al","fdc-aa","kfk-aa","ndy-aa","bmw-ab","rye-bl","oec-ab","vmw-am","iru-ai","ngq-ac","vmw-ai","vmw-av","qay-aa","mmg-ao","oba-ac","skw-am","skw-ar","skw-af","skw-as","skw-au","kjq-aj","kjq-ar","iie-ac","lmm-ab","efq-ac","tyc-ap","ola-aa","kzk-ad","qhw-ab","lke-aa","tqa-ar","tqa-ad","apa-ab","iru-af","hfs-ab","hfs-aa","dmk-ab","ccg-ad","uws-ab","cqw-ab","iru-al","rye-bk","kms-aa","ccg-ag","tba-aa","kge-ab","eoc-ab","ojw-ad","epq-aa","tqa-ah","jre-ad","uhs-ap","skw-aa","tqa-an","qvi-ab","rda-ac","skw-aj","mmg-bk","kzk-ae","bcm-ab","cqw-aa","oqa-aa","aqo-aa","rhq-ad","kfu-ae","umi-ag","qvi-ac","pqy-ac","udm-an","otc-aa","cui-ab","mmg-bg","jre-af","vmw-ak","pmi-ac","jho-ae","uws-ac","eyw-aa","mlw-ac","fcs-ac","hps-ad","hps-af","hps-aq","gdg-aa","equ-aa","rrg-be","ccg-aa","eni-ab","hik-aa","nhu-aa","mmg-bc","exs-aa","klo-ab","lcm-aa","lgi-bc","rye-bd","bta-aa","kqe-ac","bhw-ab","ahi-ab","aau-af","iso-ah","kjq-aa","ixo-am","afu-aa","skw-ax"})
        {
            var work=repository.Works.Single(candidate=>candidate.Id==id);
            if(work.FrontArtwork==null||work.BackArtwork==null)
                throw new InvalidDataException($"Missing bespoke cover pair for {id}.");
            work.CoverImage=repository.CoverFor(work);
            var detail=repository.ReadBook(work);
            if(detail.BackcoverParagraphs.Count!=2||detail.BackcoverParagraphs.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Missing two-paragraph synopsis for {id}.");
            var sample=Sample(output,$"{id}-grc",work,detail,Modes[0]);
            if(sample.tocTargets.Length!=detail.Sections.Count)
                throw new InvalidDataException($"Export omitted sections for {id}.");
            samples.Add(sample);
        }
        foreach(var id in new[]{"hgw-by","hgw-bp"})
        {
            var work=repository.Works.First(w=>w.Id==id);work.CoverImage=repository.CoverFor(work);
            var detail=repository.ReadBook(work);
            for(int i=0;i<Modes.Length;i++)samples.Add(Sample(output,id+"-"+i,work,detail,Modes[i]));
        }
        // Both actual Cleostratus books, every available reading mode, no synthetic text.
        foreach(var (id,count) in new[]{("bdq-aa",5),("bdq-ab",4)})
        {
            var work=repository.Works.Single(w=>w.Id==id);
            work.CoverImage=repository.CoverFor(work);
            var detail=repository.ReadBook(work);
            if(detail.Sections.Count!=count||work.GreekTranslated!=count||work.EnglishTranslated!=count||
                detail.BackcoverParagraphs.Count!=2||detail.BackcoverParagraphs.Any(string.IsNullOrWhiteSpace)||
                detail.Sections.Any(s=>string.IsNullOrWhiteSpace(s.Ancient)||string.IsNullOrWhiteSpace(s.Modern)||
                    string.IsNullOrWhiteSpace(s.English)||!s.EnglishDraft||string.IsNullOrWhiteSpace(s.Explanation)))
                throw new InvalidDataException("Incomplete Cleostratus edition: "+id);
            CheckFace(new BookCoverView{DataContext=work},new[]{work.DisplayTitle,work.DisplayAuthor});
            CheckFace(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)},new[]{work.DisplayTitle,work.DisplayAuthor}.Concat(detail.BackcoverParagraphs).ToArray());
            for(int i=0;i<Modes.Length;i++)
            {
                var sample=Sample(output,id+"-"+i,work,detail,Modes[i]);
                if(sample.tocTargets.Length!=count)
                    throw new InvalidDataException("Cleostratus export omitted sections: "+sample.name);
                samples.Add(sample);
            }
        }
        // Hesiod: all seven real works, every reading mode, separate coverage and visual evidence.
        var hesiodFaces=new List<object>();
        foreach(var (id,total) in new[]{("aau-aa",8),("aau-ab",13),("aau-ac",26),("aau-ad",3),("aau-ae",31),("aau-af",10),("aau-ag",32)})
        {
            var work=repository.Works.Single(candidate=>candidate.Id==id);
            work.CoverImage=repository.CoverFor(work);
            var detail=repository.ReadBook(work);
            int greek=detail.Sections.Count(s=>!string.IsNullOrWhiteSpace(s.Modern));
            int english=detail.Sections.Count(s=>!string.IsNullOrWhiteSpace(s.English));
            if(detail.Sections.Count!=total||greek!=work.GreekTranslated||english!=work.EnglishTranslated||
                detail.BackcoverParagraphs.Count!=2||detail.BackcoverParagraphs.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Hesiod inventory/synopsis mismatch: "+id);
            bool bespoke=work.FrontArtwork!=null&&work.BackArtwork!=null;
            var dynamic=new[]{work.DisplayTitle,work.DisplayAuthor};
            var front=CheckFace(new BookCoverView{DataContext=work},dynamic);
            var back=CheckFace(new BookBackcoverView{DataContext=new BackcoverPrintData(work,detail)},
                dynamic.Concat(detail.BackcoverParagraphs).ToArray());
            if(front.outsidePage||back.outsidePage||((front.minimumDynamicFontPt<=0||back.minimumDynamicFontPt<=0)))
                throw new InvalidDataException("Hesiod face layout mismatch: "+id);
            for(int i=0;i<Modes.Length;i++)
            {
                var sample=Sample(output,$"hesiod-{id}-{i}",work,detail,Modes[i]);
                int expected=i==0?total:(i==1||i==3?greek:english);
                if(sample.tocTargets.Length!=expected)
                    throw new InvalidDataException("Hesiod export omitted available sections: "+sample.name);
                samples.Add(sample);
            }
            hesiodFaces.Add(new{workId=id,total,greek,english,bespoke,front,back});
        }
        File.WriteAllText(Path.Combine(output,"hesiod-faces.json"),JsonSerializer.Serialize(hesiodFaces,new JsonSerializerOptions{WriteIndented=true}));
        var baseWork=repository.Works.First(w=>w.Id=="hgw-bp");
        var stress=new WorkRecord{Id="layout-stress",AuthorId=baseWork.AuthorId,AuthorName=baseWork.AuthorName,
            Title="ΔΟΚΙΜΗ ΜΑΚΡΟΣΚΕΛΟΥΣ ΤΙΤΛΟΥ — "+string.Join(" ",Enumerable.Repeat("ΕΚΔΟΤΙΚΗ ΔΙΑΤΑΞΗ ΚΑΙ ΑΝΤΙΠΑΡΑΒΟΛΗ",5)),
            Genre=baseWork.Genre,Bundle=baseWork.Bundle,CoverImage=baseWork.CoverImage,SeriesSeal=baseWork.SeriesSeal,AuthorPortrait=baseWork.AuthorPortrait,
            IllustrationCaption=baseWork.IllustrationCaption};
        var fixture=new BookDetail{Sections=[
            new ReadingSection{Ref="stress1",Label="Ραψωδία 1",Ancient=string.Join(" ",Enumerable.Repeat("Ἀρετὴ καὶ λόγος δοκιμή.",400)),
                Modern="Σύντομη απόδοση.",English="Short translation.",ModernDraft=true,EnglishDraft=true,Explanation="Σημείωση δοκιμής."},
            new ReadingSection{Ref="stress2",Label="Ραψωδία 2",Ancient="Ἕτερος λόγος.",Modern="Άλλος λόγος.",English="Another passage."},
            new ReadingSection{Ref="stress3",Label="Χωρίς μετάφραση",Ancient="Μόνον ἀρχαῖον κείμενον."}],
            BackcoverParagraphs=["Πρώτη παράγραφος αποκλειστικά για τη δοκιμή.","Δεύτερη παράγραφος αποκλειστικά για τη δοκιμή."],
            EditorialNote="Δοκιμαστικό κείμενο σελιδοποίησης, όχι ιστορική έκδοση."};
        samples.Add(Sample(output,"synthetic-facing",stress,fixture,Modes[3]));
        samples.Add(Sample(output,"synthetic-facing-en",stress,fixture,Modes[4]));
        // A missing language must not destroy an existing destination.
        string rejected=Path.Combine(output,"rejected.docx");
        File.WriteAllText(rejected,"KEEP");
        try
        {
            ReadingExportService.Save(stress,new BookDetail{Sections=[new ReadingSection{Ref="1",Ancient="λόγος"}]},"English",rejected);
            throw new InvalidDataException("Unexpected empty export.");
        }
        catch(InvalidOperationException)
        {
            if(File.ReadAllText(rejected)!="KEEP")throw new InvalidDataException("Existing destination was overwritten.");
        }
        finally{File.Delete(rejected);}
        File.WriteAllText(Path.Combine(output,"visual-audit.json"),JsonSerializer.Serialize(new{
            translationPass=repository.TranslationPass,works=repository.Works.Count,facesRenderedBoth=good,
            failures=bad,smallDynamicFontWarnings=small,missingTwoParagraphSummaries=missing,
            scope="All work cover/backcover faces rendered at 96 DPI; sample final files for independent validation. No individual full-book visual certification.",
            samples},new JsonSerializerOptions{WriteIndented=true}));
        if(bad>0)throw new InvalidDataException($"Cover rendering failures: {bad}; inspect faces.csv.");
    }
}
