using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml.Linq;
#if !HELLENIKA_LINUX
using System.Windows.Controls;
using System.Windows.Media.Imaging;
#endif
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Offline, local-only export. Includes no proprietary translation not present in the source corpus.</summary>
public static partial class ReadingExportService
{
    // The existing edition contract is monolingual or facing-page bilingual.
    // Never silently fall back to the original for an unknown or screen-only mode.
    internal static void RequireSupportedMode(string mode)
    {
        if(mode is not ("Αρχαίο" or "Νέα ελληνικά" or "English" or "Παράλληλα" or "Παράλληλα · Νέα ελληνικά" or "Παράλληλα · English"))
            throw new ArgumentException("Η επιλεγμένη λειτουργία δεν υποστηρίζεται στην έκδοση Α5 ή στην εξαγωγή.",nameof(mode));
    }
    private static bool IsParallel(string mode)=>mode.StartsWith("Παράλληλα",StringComparison.Ordinal);
    private static bool IsParallelEnglish(string mode)=>mode.Contains("English",StringComparison.Ordinal);
    private static string Target(ReadingSection s,string mode)=>IsParallelEnglish(mode)?s.EnglishForEdition:s.ModernForEdition;
    /// <summary>The languages of the book text in this mode; the first is the main one.</summary>
    private static string[] Languages(string mode)=>mode switch
    {
        "Νέα ελληνικά"=>["el"],"English"=>["en"],
        _ when IsParallel(mode)=>["grc",IsParallelEnglish(mode)?"en":"el"],
        _=>["grc"]
    };
    private static string LangAttributes(string language)=>$" lang='{language}' xml:lang='{language}'";
    private static string Selected(ReadingSection s,string mode)=>mode switch
    {
        "Νέα ελληνικά"=>s.ModernForEdition,
        "English"=>s.EnglishForEdition,
        _ when IsParallel(mode)=>!string.IsNullOrWhiteSpace(s.Ancient)&&!string.IsNullOrWhiteSpace(Target(s,mode))
          ?"Αρχαίο πρωτότυπο:\n"+s.AncientForEdition+"\n\n"+(IsParallelEnglish(mode)?"English translation:\n":"Νεοελληνική απόδοση:\n")+Target(s,mode):"",
        _=>s.AncientForEdition
    };
    // Contents are generated from actual edition-section metadata, never guessed chapter names.
    // An export includes only sections having the selected language/text.
    private static List<(int index, ReadingSection section, string text)> Entries(BookDetail detail,string mode) =>
        detail.Sections.Select((section,index)=>(index,section,text:Selected(section,mode)))
           .Where(row=>!string.IsNullOrWhiteSpace(row.text)).ToList();
    private static string Anchor(int index)=>$"section-{index+1:D5}";
    private static string ChapterLabel(ReadingSection section,int index)=>
        GreekTypography.UpperTitle(string.IsNullOrWhiteSpace(section.Label)?$"Ενότητα {index+1}":section.Label);
    public static void Save(WorkRecord work,BookDetail detail,string mode,string path,ReaderTypography? typography=null)
    {
        RequireSupportedMode(mode);
        var type=typography??ReaderTypography.Default;
        var extension=Path.GetExtension(path).ToLowerInvariant();
        if(Entries(detail,mode).Count==0)
            throw new InvalidOperationException("Δεν υπάρχουν διαθέσιμες πλήρεις ενότητες για τη συγκεκριμένη γλώσσα/αντιπαραβολή.");
        string full=Path.GetFullPath(path);
        string temporary=full+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            switch(extension)
            {
                case ".txt": SaveText(work,detail,mode,temporary);break;
                case ".html": SaveHtml(work,detail,mode,temporary,type);break;
                case ".epub": SaveEpub(work,detail,mode,temporary,type);break;
                case ".docx": SaveDocx(work,detail,mode,temporary,type);break;
#if HELLENIKA_LINUX
                case ".pdf": SavePdf(work,detail,mode,temporary);break;
#else
                case ".pdf": DirectPdfExport.Save(A5BookPrintService.Build(work,detail,mode,typography:type),work.Title,temporary);break;
#endif
                default:throw new ArgumentException("Μη υποστηριζόμενη μορφή εξαγωγής.");
            }
            File.Move(temporary,full,true);
        }
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    private static void SaveText(WorkRecord work,BookDetail detail,string mode,string path)
    {
        var sections=Entries(detail,mode);
        var sb=new StringBuilder().AppendLine(GreekTypography.UpperTitle(work.AuthorName))
            .AppendLine(GreekTypography.UpperTitle(work.Title)).AppendLine(mode).AppendLine();
        sb.AppendLine($"Διαθέσιμες ενότητες: {sections.Count}/{detail.Sections.Count}").AppendLine();
        if(!string.IsNullOrWhiteSpace(detail.EditorialNote))sb.AppendLine("ΕΚΔΟΤΙΚΗ ΕΙΣΑΓΩΓΗ").AppendLine(detail.EditorialNote).AppendLine();
        sb.AppendLine("ΠΕΡΙΕΧΟΜΕΝΑ").AppendLine();
        foreach(var (index,section,_) in sections)
            sb.AppendLine($"{index+1}. {ChapterLabel(section,index)}");
        if(sections.Count==0)sb.AppendLine("Δεν υπάρχουν ενότητες στην επιλεγμένη γλώσσα.");
        sb.AppendLine();
        foreach(var (index,section,body) in sections)
        {
            sb.AppendLine($"{index+1}. {ChapterLabel(section,index)}").AppendLine(body).AppendLine();
            if(!string.IsNullOrWhiteSpace(section.EditionExplanation))
                sb.AppendLine("ΣΗΜΕΙΩΣΕΙΣ · ΕΠΕΞΗΓΗΣΕΙΣ").AppendLine(section.EditionExplanation).AppendLine();
        }
        if(detail.SourcesFor(mode).Count>0)sb.AppendLine(BookDetail.SourcesHeading).AppendLine().AppendLine(detail.SourcesText(mode)).AppendLine();
        var bibliography=SourceBibliography.EditionAppendix(work.Id,sections.Select(row=>row.section));
        if(bibliography.Length>0)sb.AppendLine(SourceBibliography.EditionAppendixHeading).AppendLine()
            .AppendLine(string.Join("\n\n",bibliography)).AppendLine();
        sb.AppendLine("ΟΠΙΣΘΟΦΥΛΛΟ").AppendLine();
        foreach(var paragraph in detail.BackcoverParagraphs.Take(2))sb.AppendLine(paragraph).AppendLine();
        if(detail.BackcoverParagraphs.Count<2)sb.AppendLine("Εκκρεμεί η τεκμηριωμένη σύνοψη δύο παραγράφων.");
        File.WriteAllText(path,sb.ToString(),new UTF8Encoding(true));
    }
    internal static string BackcoverDescription(BookDetail detail)=>detail.BackcoverParagraphs.Count>=2
        ?string.Join("\n\n",detail.BackcoverParagraphs.Take(2))
        :"Δεν έχει καταχωριστεί τεκμηριωμένη σύνοψη δύο παραγράφων.";
    private static string H(string text)=>WebUtility.HtmlEncode(text);
    // Only whole https lines become links; everything else stays encoded text.
    private static string Linked(string text)=>string.Join("<br/>",text.Replace("\r\n","\n").Split('\n').Select(line=>
    {
        int at=line.IndexOf("https://",StringComparison.Ordinal);
        if(at<0||!Uri.TryCreate(line[at..].Trim(),UriKind.Absolute,out var uri)||line[at..].Trim().Contains(' '))return H(line);
        return H(line[..at])+"<a href='"+H(uri.AbsoluteUri).Replace("'","&#39;")+"'>"+H(line[at..].Trim())+"</a>";
    }));
    private static string ContentsHtml(BookDetail detail,string mode)
    {
        var sb=new StringBuilder("<nav id='toc' aria-label='Περιεχόμενα'><h2>ΠΕΡΙΕΧΟΜΕΝΑ</h2><ol>");
        foreach(var (index,section,_) in Entries(detail,mode))
            sb.Append("<li><a href='#").Append(Anchor(index)).Append("'>")
              .Append(H(ChapterLabel(section,index))).Append("</a></li>");
        sb.Append("</ol></nav>");
        return sb.ToString();
    }
    private static string Body(WorkRecord work,BookDetail detail,string mode,string front,string back)
    {
        var sb=new StringBuilder();
        // The Linux reader has no cover composer yet and passes no artwork.
        if(front.Length>0)sb.Append("<figure class='cover-face'><img src='").Append(H(front)).Append("' alt='").Append(H(GreekTypography.UpperTitle(work.Title))).Append("'/></figure>");
        sb.Append("<header class='running'><div class='author'>")
            .Append(H(GreekTypography.UpperTitle(work.AuthorName))).Append("</div><h1>")
            .Append(H(GreekTypography.UpperTitle(work.Title))).Append("</h1></header>");
        sb.Append("<p class='coverage'>Διαθέσιμες ενότητες: ").Append(Entries(detail,mode).Count).Append("/").Append(detail.Sections.Count).Append("</p>");
        if(!string.IsNullOrWhiteSpace(detail.EditorialNote))sb.Append("<section class='preface'><h2>ΕΚΔΟΤΙΚΗ ΕΙΣΑΓΩΓΗ</h2><p>").Append(H(detail.EditorialNote)).Append("</p></section>");
        sb.Append(ContentsHtml(detail,mode));
        foreach(var (index,sec,text) in Entries(detail,mode))
        {
            sb.Append("<article id='").Append(Anchor(index)).Append("' class='")
              .Append(IsParallel(mode)?"spread":"chapter").Append("'><h2>")
              .Append(H(ChapterLabel(sec,index))).Append("</h2>");
            if(IsParallel(mode))
            {
                sb.Append("<section class='verso'").Append(LangAttributes("grc")).Append("><h3>Αρχαίο πρωτότυπο · αριστερή σελίδα</h3><p>")
                  .Append(H(sec.AncientForEdition).Replace("\r\n","\n").Replace("\n","<br/>"))
                  .Append("</p></section><section class='recto'")
                  .Append(LangAttributes(IsParallelEnglish(mode)?"en":"el"))
                  .Append("><h3>").Append(IsParallelEnglish(mode)?"English translation":"Νεοελληνική απόδοση")
                  .Append(" · δεξιά σελίδα</h3><p>")
                  .Append(H(Target(sec,mode)).Replace("\r\n","\n").Replace("\n","<br/>"))
                  .Append("</p></section>");
            }
            else sb.Append("<p").Append(LangAttributes(Languages(mode)[0])).Append('>')
                   .Append(H(text).Replace("\r\n","\n").Replace("\n","<br/>"))
                   .Append("</p>");
            if(!string.IsNullOrWhiteSpace(sec.EditionExplanation))
                sb.Append("<aside class='notes'><h3>Σημειώσεις – επεξηγήσεις</h3><p>")
                  .Append(H(sec.EditionExplanation).Replace("\r\n","\n").Replace("\n","<br/>"))
                  .Append("</p></aside>");
            sb.Append("</article>");
        }
        if(detail.SourcesFor(mode).Count>0)
        {
            sb.Append("<section class='sources'><h2>").Append(BookDetail.SourcesHeading).Append("</h2>");
            foreach(var source in detail.SourcesFor(mode))
                sb.Append("<p>").Append(Linked(source.Text)).Append("</p>");
            sb.Append("</section>");
        }
        var bibliography=SourceBibliography.EditionAppendix(work.Id,Entries(detail,mode).Select(row=>row.section));
        if(bibliography.Length>0)
        {
            sb.Append("<section class='sources bibliography' lang='el' xml:lang='el'><h2>")
                .Append(SourceBibliography.EditionAppendixHeading).Append("</h2>");
            foreach(var reference in bibliography)
                sb.Append("<p>").Append(Linked(reference)).Append("</p>");
            sb.Append("</section>");
        }
        // The summary already belongs to the composed backcover. Keep it
        // accessible as the image description, without displaying it twice.
        if(back.Length==0)
        {
            sb.Append("<aside class='backcover'><h2>ΟΠΙΣΘΟΦΥΛΛΟ</h2><p>").Append(H(BackcoverDescription(detail))).Append("</p></aside>");
            return sb.ToString();
        }
        sb.Append("<aside class='backcover'><figure class='cover-face'><img src='").Append(H(back))
          .Append("' alt='").Append(H("Οπισθόφυλλο · "+BackcoverDescription(detail)).Replace("'","&#39;"))
          .Append("'/></figure></aside>");
        return sb.ToString();
    }
    private static string CssString(string text)
    {
        var sb=new StringBuilder("\"");
        foreach(char c in text)
        {
            if(c is '"' or '\\' or '<' or '>'||char.IsControl(c))sb.Append('\\').Append(((int)c).ToString("x")).Append(' ');
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }
    private static void SaveHtml(WorkRecord work,BookDetail detail,string mode,string path,ReaderTypography type)
    {
#if HELLENIKA_LINUX
        string front="",back="";
#else
        string front="data:image/png;base64,"+Convert.ToBase64String(CoverArtworkExport.Front(work));
        string back="data:image/png;base64,"+Convert.ToBase64String(CoverArtworkExport.Back(work,detail));
#endif
        var html="<!doctype html><html lang='el'><head><meta charset='utf-8'/><title>"+H(work.Title)+
            "</title><style>"+
            "*{box-sizing:border-box}body{"+type.Css+";line-height:1.42;max-width:148mm;margin:0 auto;padding:15mm;background:#fdfaf1;color:#253044}"+
            "h1{font-size:17pt;color:#744e22;text-align:center}h2{font-size:12pt;border-bottom:.3pt solid #bba67f}h3{font-size:10pt}"+
            ".author{font-size:9pt;letter-spacing:.06em}.cover-face{margin:0;break-after:page}.cover-face img{display:block;width:100%;height:auto;object-fit:contain}.backcover{break-before:page}.backcover-text{font-size:10pt}"+
            ".sources{font-size:9pt;overflow-wrap:anywhere}.notes{font-size:9pt;border-top:.3pt solid #bba67f;margin-top:8mm;break-inside:avoid}.spread{display:grid;grid-template-columns:1fr 1fr;column-gap:5mm}"+
            ".spread>h2,.spread>.notes{grid-column:1/-1}.verso,.recto{min-width:0}#toc{break-after:page}"+
            "@page{size:148mm 210mm;margin:23mm 14mm 21mm 19mm;@top-center{content:"+CssString(GreekTypography.UpperTitle(work.AuthorName)+" | "+GreekTypography.UpperTitle(work.Title))+";font:8pt Georgia;color:#334455}@bottom-center{content:counter(page);font:8pt Georgia;color:#334455}}"+
            "@page:left{margin-left:14mm;margin-right:19mm}"+
            "@page:right{margin-left:19mm;margin-right:14mm}"+
            "@page cover{size:148mm 210mm;margin:0;@top-center{content:none}@bottom-center{content:none}}"+
            "@media print{body{max-width:none;margin:0;padding:0;background:white}"+
            ".cover-face{page:cover;break-before:page;break-after:page;margin:0}.cover-face img{width:148mm;height:210mm;object-fit:contain}.backcover{page:cover;break-before:page}.backcover .cover-face{break-before:auto;break-after:auto}"+
            ".spread{display:block;break-before:left}.spread>.verso{break-before:left}.spread>.recto{break-before:right}"+
            "article.chapter{break-before:page}h2,h3{break-after:avoid}}"+
            "</style></head><body>"+Body(work,detail,mode,front,back)+"</body></html>";
        File.WriteAllText(path,html,new UTF8Encoding(false));
    }
    private static void Entry(ZipArchive zip,string name,string data,CompressionLevel level=CompressionLevel.Optimal)
    {
        var entry=zip.CreateEntry(name,level);
        using var writer=new StreamWriter(entry.Open(),new UTF8Encoding(false));writer.Write(data);
    }
    private static void BinaryEntry(ZipArchive zip,string name,byte[] data)
    {
        using var stream=zip.CreateEntry(name,CompressionLevel.Optimal).Open();stream.Write(data);
    }
    private static void SaveEpub(WorkRecord work,BookDetail detail,string mode,string path,ReaderTypography type)
    {
        using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
        Entry(zip,"mimetype","application/epub+zip",CompressionLevel.NoCompression);
        Entry(zip,"META-INF/container.xml","<?xml version='1.0' encoding='UTF-8'?><container version='1.0' xmlns='urn:oasis:names:tc:opendocument:xmlns:container'><rootfiles><rootfile full-path='OEBPS/content.opf' media-type='application/oebps-package+xml'/></rootfiles></container>");
#if HELLENIKA_LINUX
        const string coverFile="",backFile="",coverItems="";
#else
        const string coverFile="cover.png",backFile="backcover.png",
            coverItems="<item id='cover' href='cover.png' media-type='image/png' properties='cover-image'/><item id='backcover' href='backcover.png' media-type='image/png'/>";
        BinaryEntry(zip,"OEBPS/cover.png",CoverArtworkExport.Front(work));
        BinaryEntry(zip,"OEBPS/backcover.png",CoverArtworkExport.Back(work,detail));
#endif
        var xhtml="<?xml version='1.0' encoding='UTF-8'?><html xmlns='http://www.w3.org/1999/xhtml' lang='el' xml:lang='el'><head><title>"+H(work.Title)+"</title><meta charset='utf-8'/><style type='text/css'>"+
            "body{"+type.Css+";line-height:1.5}.spread{display:block}"+
            ".verso{break-before:left}.recto{break-before:right}.notes{font-size:.85em}"+
            "h2{break-after:avoid}.cover-face{margin:0;break-after:page}.cover-face img{max-width:100%;height:auto}.backcover{break-before:page}</style></head><body>"+Body(work,detail,mode,coverFile,backFile)+"</body></html>";
        Entry(zip,"OEBPS/book.xhtml",xhtml);
        var links=new StringBuilder();
        foreach(var (index,section,_) in Entries(detail,mode))
            links.Append("<li><a href='book.xhtml#").Append(Anchor(index)).Append("'>")
                 .Append(H(ChapterLabel(section,index))).Append("</a></li>");
        var nav="<?xml version='1.0' encoding='UTF-8'?><html xmlns='http://www.w3.org/1999/xhtml' xmlns:epub='http://www.idpf.org/2007/ops' lang='el' xml:lang='el'><head><title>Περιεχόμενα</title></head><body><nav epub:type='toc' id='toc'><h1>Περιεχόμενα</h1><ol>"+links+"</ol></nav></body></html>";
        Entry(zip,"OEBPS/nav.xhtml",nav);
        var id=Guid.NewGuid().ToString("N");
        var opf="<?xml version='1.0' encoding='UTF-8'?><package xmlns='http://www.idpf.org/2007/opf' version='3.0' unique-identifier='bookid'><metadata xmlns:dc='http://purl.org/dc/elements/1.1/'><dc:identifier id='bookid'>urn:uuid:"+id+"</dc:identifier><dc:title>"+H(work.Title)+"</dc:title><dc:creator>"+H(work.AuthorName)+"</dc:creator>"+string.Concat(Languages(mode).Select(l=>"<dc:language>"+l+"</dc:language>"))+"<meta property='dcterms:modified'>"+DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")+"</meta></metadata><manifest>"+coverItems+"<item id='text' href='book.xhtml' media-type='application/xhtml+xml'/><item id='nav' href='nav.xhtml' media-type='application/xhtml+xml' properties='nav'/></manifest><spine><itemref idref='text'/></spine></package>";
        Entry(zip,"OEBPS/content.opf",opf);
    }
#if !HELLENIKA_LINUX
    private static XElement HeadingStyle(XNamespace ns,string id,string name,int halfPoints,int? outline)=>
        new(ns+"style",new XAttribute(ns+"type","paragraph"),new XAttribute(ns+"styleId",id),
            new XElement(ns+"name",new XAttribute(ns+"val",name)),
            new XElement(ns+"basedOn",new XAttribute(ns+"val","Normal")),
            new XElement(ns+"next",new XAttribute(ns+"val","Normal")),
            new XElement(ns+"qFormat"),
            new XElement(ns+"pPr",new XElement(ns+"keepNext"),
              new XElement(ns+"spacing",new XAttribute(ns+"before","200"),new XAttribute(ns+"after","120")),
              outline is { } level?new XElement(ns+"outlineLvl",new XAttribute(ns+"val",level)):new XElement(ns+"jc",new XAttribute(ns+"val","center"))),
            new XElement(ns+"rPr",new XElement(ns+"b"),new XElement(ns+"color",new XAttribute(ns+"val","744E22")),
              new XElement(ns+"sz",new XAttribute(ns+"val",halfPoints))));
    private static void SaveDocx(WorkRecord work,BookDetail detail,string mode,string path,ReaderTypography type)
    {
        // A minimum-valid OOXML Word package (no third-party dependency or online requirement).
        using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
        Entry(zip,"[Content_Types].xml","<?xml version='1.0' encoding='UTF-8'?><Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Default Extension='png' ContentType='image/png'/><Override PartName='/word/blankHeader.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml'/><Override PartName='/word/blankFooter.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml'/><Override PartName='/word/document.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml'/><Override PartName='/word/header1.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml'/><Override PartName='/word/footer1.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml'/><Override PartName='/word/styles.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml'/><Override PartName='/word/settings.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml'/></Types>");
        Entry(zip,"_rels/.rels","<?xml version='1.0' encoding='UTF-8'?><Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument' Target='word/document.xml'/></Relationships>");
        const string W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var ns=XNamespace.Get(W);
        // Page fields are recalculated by Word/compatible editors for the user's actual pagination.
        Entry(zip,"word/_rels/document.xml.rels",
          "<?xml version='1.0' encoding='UTF-8'?><Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>"+
          "<Relationship Id='rIdHeader' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/header' Target='header1.xml'/>"+
          "<Relationship Id='rIdFooter' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer' Target='footer1.xml'/>"+
          "<Relationship Id='rIdStyles' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles' Target='styles.xml'/>"+
          "<Relationship Id='rIdSettings' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/settings' Target='settings.xml'/>"+
          "<Relationship Id='rIdBlankHeader' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/header' Target='blankHeader.xml'/>"+
          "<Relationship Id='rIdBlankFooter' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer' Target='blankFooter.xml'/>"+
          "<Relationship Id='rIdFront' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/image' Target='media/cover.png'/>"+
          "<Relationship Id='rIdBack' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/image' Target='media/backcover.png'/>"+
          (work.SeriesSeal!=null?"<Relationship Id='rIdSeal' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/image' Target='media/seal.png'/>":"")+
          "</Relationships>");
        Entry(zip,"word/blankHeader.xml",new XElement(ns+"hdr",new XElement(ns+"p")).ToString());
        Entry(zip,"word/blankFooter.xml",new XElement(ns+"ftr",new XElement(ns+"p")).ToString());
        BinaryEntry(zip,"word/media/cover.png",CoverArtworkExport.Front(work));
        BinaryEntry(zip,"word/media/backcover.png",CoverArtworkExport.Back(work,detail));
        if(work.SeriesSeal is {} seal)
        {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(seal));
            using var png=new MemoryStream();encoder.Save(png);
            BinaryEntry(zip,"word/media/seal.png",png.ToArray());
        }
        Entry(zip,"word/settings.xml",new XDocument(new XElement(ns+"settings",
          new XElement(ns+"mirrorMargins"),new XElement(ns+"autoHyphenation",new XAttribute(ns+"val",type.Hyphenation?"true":"false")),new XElement(ns+"updateFields",new XAttribute(ns+"val","true")))).ToString());
        Entry(zip,"word/styles.xml",new XDocument(new XElement(ns+"styles",new XElement(ns+"docDefaults",
          new XElement(ns+"rPrDefault",new XElement(ns+"rPr",new XElement(ns+"rFonts",new XAttribute(ns+"ascii",type.Font),new XAttribute(ns+"hAnsi",type.Font),new XAttribute(ns+"cs",type.Font)),new XElement(ns+"sz",new XAttribute(ns+"val",type.HalfPoints)),new XElement(ns+"lang",new XAttribute(ns+"val",Languages(mode)[0])))),
          new XElement(ns+"pPrDefault",new XElement(ns+"pPr",new XElement(ns+"spacing",new XAttribute(ns+"after","0"),new XAttribute(ns+"line","341"),new XAttribute(ns+"lineRule","auto")),new XElement(ns+"jc",new XAttribute(ns+"val",type.WordAlignment))))),
          new XElement(ns+"style",new XAttribute(ns+"type","paragraph"),new XAttribute(ns+"default","1"),new XAttribute(ns+"styleId","Normal"),
            new XElement(ns+"name",new XAttribute(ns+"val","Normal")),new XElement(ns+"qFormat")),
          HeadingStyle(ns,"Title","Title",32,null),
          HeadingStyle(ns,"Heading1","heading 1",26,0),
          HeadingStyle(ns,"Heading2","heading 2",22,1))).ToString());
        Entry(zip,"word/header1.xml",new XDocument(new XElement(ns+"hdr",
          new XElement(ns+"p",new XElement(ns+"pPr",new XElement(ns+"jc",new XAttribute(ns+"val","center"))),
           new XElement(ns+"r",new XElement(ns+"t",GreekTypography.UpperTitle(work.AuthorName)+" | "+GreekTypography.UpperTitle(work.Title)))))).ToString());
        Entry(zip,"word/footer1.xml",new XDocument(new XElement(ns+"ftr",
          new XElement(ns+"p",new XElement(ns+"pPr",new XElement(ns+"jc",new XAttribute(ns+"val","center"))),
           new XElement(ns+"fldSimple",new XAttribute(ns+"instr","PAGE"),
            new XElement(ns+"r",new XElement(ns+"t","1")))))).ToString());
        XElement? Style(string? id)=>id==null?null:new XElement(ns+"pPr",new XElement(ns+"pStyle",new XAttribute(ns+"val",id)));
        XElement paragraph(string t,string? style=null)=>new(ns+"p",Style(style),new XElement(ns+"r",new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),t)));
        XElement bodyText(string text,string language)
        {
            var p=paragraph("");
            p.Elements(ns+"r").Remove();
            var run=new XElement(ns+"r",new XElement(ns+"rPr",new XElement(ns+"lang",new XAttribute(ns+"val",language))));
            var lines=text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            for(int i=0;i<lines.Length;i++)
            {
                if(i>0)run.Add(new XElement(ns+"br"));
                run.Add(new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),lines[i]));
            }
            p.Add(run);return p;
        }
        // The editable text, physical page breaks, TOC targets and facing
        // pairs are derived from the exact same measured plan as preview/PDF.
        var plan=A5BookPrintService.Build(work,detail,mode,typography:type);
        var body=new XElement(ns+"body");
        var front=DocxBookArtwork.Face("rIdFront",1,"ΕΞΩΦΥΛΛΟ",work.DisplayAuthor+" · "+work.DisplayTitle);
        DocxBookArtwork.EndSection(front,false);body.Add(front);
        for(int pageIndex=1;pageIndex<plan.Pages.Count-1;pageIndex++)
        {
            var page=plan.Pages[pageIndex].Child;
            var paragraphs=new List<XElement>();
            if(page.Tag is string kind&&kind=="title")
            {
                if(work.SeriesSeal!=null)paragraphs.Add(DocxBookArtwork.Seal("rIdSeal"));
                paragraphs.Add(paragraph("ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ","Title"));
                paragraphs.Add(paragraph(GreekTypography.UpperTitle(work.AuthorName),"Title"));
                paragraphs.Add(paragraph(GreekTypography.UpperTitle(work.Title),"Title"));
                paragraphs.Add(paragraph(GreekTypography.UpperTitle(mode),"Heading2"));
                paragraphs.Add(paragraph($"Διαθέσιμες ενότητες: {Entries(detail,mode).Count}/{detail.Sections.Count}"));
            }
            else if(page.Tag is string toc&&toc=="toc")
            {
                paragraphs.Add(paragraph("ΠΕΡΙΕΧΟΜΕΝΑ","Heading1"));
                foreach(var button in page.Children.OfType<Button>())
                {
                    if(button.Tag is not A5BookPrintService.TocTarget t)continue;
                    var section=detail.Sections[t.SectionIndex];
                    var link=new XElement(ns+"hyperlink",new XAttribute(ns+"anchor",$"sec_{t.SectionIndex+1:D5}"),
                        new XElement(ns+"r",new XElement(ns+"t",ChapterLabel(section,t.SectionIndex))));
                    paragraphs.Add(new XElement(ns+"p",
                        new XElement(ns+"pPr",new XElement(ns+"tabs",
                            new XElement(ns+"tab",new XAttribute(ns+"val","right"),new XAttribute(ns+"leader","dot"),new XAttribute(ns+"pos","6500")))),
                        link,new XElement(ns+"r",new XElement(ns+"tab")),
                        new XElement(ns+"fldSimple",new XAttribute(ns+"instr",$"PAGEREF sec_{t.SectionIndex+1:D5} \\h"),
                            new XElement(ns+"r",new XElement(ns+"t",t.PageNumber.ToString(System.Globalization.CultureInfo.InvariantCulture))))));
                }
            }
            else if(page.Tag is A5BookPrintService.LeafInfo leaf)
            {
                if(leaf.Continuation==0)
                {
                    var heading=paragraph(GreekTypography.UpperTitle(leaf.Label),leaf.IsTranslation?"Heading2":"Heading1");
                    if(!leaf.IsTranslation&&leaf.SectionIndex is int index)
                    {
                        var id=(index+1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                        heading.Element(ns+"r")!.AddBeforeSelf(new XElement(ns+"bookmarkStart",new XAttribute(ns+"id",id),new XAttribute(ns+"name",$"sec_{index+1:D5}")));
                        heading.Add(new XElement(ns+"bookmarkEnd",new XAttribute(ns+"id",id)));
                    }
                    paragraphs.Add(heading);
                }
                paragraphs.Add(bodyText(leaf.Body,leaf.IsTranslation?(IsParallelEnglish(mode)?"en":"el"):Languages(mode)[0]));
            }
            else if(page.Tag is string blank&&blank=="blank")paragraphs.Add(paragraph(""));
            else throw new InvalidDataException("Unknown page in shared A5 plan.");
            if(paragraphs.Count==0)throw new InvalidDataException("Empty DOCX page plan.");
            if(pageIndex>1)DocxBookArtwork.BreakBefore(paragraphs[0]);
            body.Add(paragraphs);
        }
        DocxBookArtwork.EndSection(body.Elements(ns+"p").Last(),true);
        body.Add(DocxBookArtwork.Face("rIdBack",2,"ΟΠΙΣΘΟΦΥΛΛΟ",BackcoverDescription(detail)));
        body.Add(DocxBookArtwork.Section(false));
        var document=new XDocument(new XDeclaration("1.0","UTF-8","yes"),new XElement(ns+"document",new XAttribute(XNamespace.Xmlns+"w",W),body));
        Entry(zip,"word/document.xml",document.ToString(SaveOptions.DisableFormatting));
    }
#endif
}