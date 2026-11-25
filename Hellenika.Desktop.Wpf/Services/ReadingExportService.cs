using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml.Linq;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Offline, local-only export. Includes no proprietary translation not present in the source corpus.</summary>
public static class ReadingExportService
{
    private static bool IsParallel(string mode)=>mode.StartsWith("Παράλληλα",StringComparison.Ordinal);
    private static bool IsParallelEnglish(string mode)=>mode.Contains("English",StringComparison.Ordinal);
    private static string Target(ReadingSection s,string mode)=>IsParallelEnglish(mode)?s.English:s.Modern;
    private static string Selected(ReadingSection s,string mode)=>mode switch
    {
        "Νέα ελληνικά"=>s.Modern,
        "English"=>s.English,
        _ when IsParallel(mode)=>!string.IsNullOrWhiteSpace(s.Ancient)&&!string.IsNullOrWhiteSpace(Target(s,mode))
          ?"Αρχαίο πρωτότυπο:\n"+s.Ancient+"\n\n"+(IsParallelEnglish(mode)?"English translation:\n":"Νεοελληνική απόδοση:\n")+Target(s,mode):"",
        _=>s.Ancient
    };
    // Contents are generated from actual edition-section metadata, never guessed chapter names.
    // An export includes only sections having the selected language/text.
    private static List<(int index, ReadingSection section, string text)> Entries(BookDetail detail,string mode) =>
        detail.Sections.Select((section,index)=>(index,section,text:Selected(section,mode)))
           .Where(row=>!string.IsNullOrWhiteSpace(row.text)).ToList();
    private static string Anchor(int index)=>$"section-{index+1:D5}";
    private static string ChapterLabel(ReadingSection section,int index)=>
        GreekTypography.UpperTitle(string.IsNullOrWhiteSpace(section.Label)?$"Ενότητα {index+1}":section.Label);
    public static void Save(WorkRecord work,BookDetail detail,string mode,string path)
    {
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
                case ".html": SaveHtml(work,detail,mode,temporary);break;
                case ".epub": SaveEpub(work,detail,mode,temporary);break;
                case ".docx": SaveDocx(work,detail,mode,temporary);break;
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
            if(!string.IsNullOrWhiteSpace(section.Explanation))
                sb.AppendLine("ΣΗΜΕΙΩΣΕΙΣ · ΕΠΕΞΗΓΗΣΕΙΣ").AppendLine(section.Explanation).AppendLine();
        }
        sb.AppendLine("ΟΠΙΣΘΟΦΥΛΛΟ").AppendLine();
        foreach(var paragraph in detail.BackcoverParagraphs.Take(2))sb.AppendLine(paragraph).AppendLine();
        if(detail.BackcoverParagraphs.Count<2)sb.AppendLine("Εκκρεμεί η τεκμηριωμένη σύνοψη δύο παραγράφων.");
        File.WriteAllText(path,sb.ToString(),new UTF8Encoding(true));
    }
    private static string H(string text)=>WebUtility.HtmlEncode(text);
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
        var sb=new StringBuilder().Append("<figure class='cover-face'><img src='").Append(H(front)).Append("' alt='").Append(H(GreekTypography.UpperTitle(work.Title))).Append("'/></figure>").Append("<header class='running'><div class='author'>")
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
                sb.Append("<section class='verso' lang='grc'><h3>Αρχαίο πρωτότυπο · αριστερή σελίδα</h3><p>")
                  .Append(H(sec.Ancient).Replace("\r\n","\n").Replace("\n","<br/>"))
                  .Append("</p></section><section class='recto' lang='")
                  .Append(IsParallelEnglish(mode)?"en":"el")
                  .Append("'><h3>").Append(IsParallelEnglish(mode)?"English translation":"Νεοελληνική απόδοση")
                  .Append(" · δεξιά σελίδα</h3><p>")
                  .Append(H(Target(sec,mode)).Replace("\r\n","\n").Replace("\n","<br/>"))
                  .Append("</p></section>");
            }
            else sb.Append("<p>").Append(H(text).Replace("\r\n","\n").Replace("\n","<br/>"))
                   .Append("</p>");
            if(!string.IsNullOrWhiteSpace(sec.Explanation))
                sb.Append("<aside class='notes'><h3>Σημειώσεις – επεξηγήσεις</h3><p>")
                  .Append(H(sec.Explanation).Replace("\r\n","\n").Replace("\n","<br/>"))
                  .Append("</p></aside>");
            sb.Append("</article>");
        }
        // A printable last page, in the same dark scholarly palette as the WPF backcover.
        sb.Append("<aside class='backcover'><figure class='cover-face'><img src='").Append(H(back)).Append("' alt='Οπισθόφυλλο'/></figure><div class='backcover-text'><h2>").Append(H(GreekTypography.UpperTitle(work.Title))).Append("</h2>");
        if(detail.BackcoverParagraphs.Count>=2)
           foreach(var para in detail.BackcoverParagraphs.Take(2))
               sb.Append("<p>").Append(H(para)).Append("</p>");
        else sb.Append("<p>Δεν έχει καταχωριστεί τεκμηριωμένη σύνοψη δύο παραγράφων.</p>");
        sb.Append("</div></aside>");
        return sb.ToString();
    }
    private static void SaveHtml(WorkRecord work,BookDetail detail,string mode,string path)
    {
        string front="data:image/png;base64,"+Convert.ToBase64String(CoverArtworkExport.Front(work));
        string back="data:image/png;base64,"+Convert.ToBase64String(CoverArtworkExport.Back(work,detail));
        var html="<!doctype html><html lang='el'><head><meta charset='utf-8'/><title>"+H(work.Title)+
            "</title><style>"+
            "*{box-sizing:border-box}body{font:10.6pt/1.42 Georgia,serif;max-width:148mm;margin:0 auto;padding:15mm;background:#fdfaf1;color:#253044}"+
            "h1{font-size:17pt;color:#744e22;text-align:center}h2{font-size:12pt;border-bottom:.3pt solid #bba67f}h3{font-size:10pt}"+
            ".author{font-size:9pt;letter-spacing:.06em}.cover-face{margin:0;break-after:page}.cover-face img{display:block;width:100%;height:auto;object-fit:contain}.backcover{break-before:page}.backcover-text{font-size:10pt}"+
            ".notes{font-size:9pt;border-top:.3pt solid #bba67f;margin-top:8mm;break-inside:avoid}.spread{display:grid;grid-template-columns:1fr 1fr;column-gap:5mm}"+
            ".spread>h2,.spread>.notes{grid-column:1/-1}.verso,.recto{min-width:0}#toc{break-after:page}"+
            "@page{size:148mm 210mm;margin:23mm 14mm 21mm 19mm;@top-center{content:\""+H(GreekTypography.UpperTitle(work.AuthorName)+" | "+GreekTypography.UpperTitle(work.Title)).Replace("\"", "")+"\";font:8pt Georgia;color:#334455}@bottom-center{content:counter(page);font:8pt Georgia;color:#334455}}"+
            "@page:left{margin-left:14mm;margin-right:19mm}"+
            "@page:right{margin-left:19mm;margin-right:14mm}"+
            "@media print{body{max-width:none;padding:0;background:white}"+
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
    private static void SaveEpub(WorkRecord work,BookDetail detail,string mode,string path)
    {
        using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
        Entry(zip,"mimetype","application/epub+zip",CompressionLevel.NoCompression);
        Entry(zip,"META-INF/container.xml","<?xml version='1.0' encoding='UTF-8'?><container version='1.0' xmlns='urn:oasis:names:tc:opendocument:xmlns:container'><rootfiles><rootfile full-path='OEBPS/content.opf' media-type='application/oebps-package+xml'/></rootfiles></container>");
        BinaryEntry(zip,"OEBPS/cover.png",CoverArtworkExport.Front(work));
        BinaryEntry(zip,"OEBPS/backcover.png",CoverArtworkExport.Back(work,detail));
        var xhtml="<?xml version='1.0' encoding='UTF-8'?><html xmlns='http://www.w3.org/1999/xhtml'><head><title>"+H(work.Title)+"</title><meta charset='utf-8'/><style type='text/css'>"+
            "body{font-family:serif;line-height:1.5}.spread{display:block}"+
            ".verso{break-before:left}.recto{break-before:right}.notes{font-size:.85em}"+
            "h2{break-after:avoid}.cover-face{margin:0;break-after:page}.cover-face img{max-width:100%;height:auto}.backcover{break-before:page}</style></head><body>"+Body(work,detail,mode,"cover.png","backcover.png")+"</body></html>";
        Entry(zip,"OEBPS/book.xhtml",xhtml);
        var links=new StringBuilder();
        foreach(var (index,section,_) in Entries(detail,mode))
            links.Append("<li><a href='book.xhtml#").Append(Anchor(index)).Append("'>")
                 .Append(H(ChapterLabel(section,index))).Append("</a></li>");
        var nav="<?xml version='1.0' encoding='UTF-8'?><html xmlns='http://www.w3.org/1999/xhtml' xmlns:epub='http://www.idpf.org/2007/ops'><head><title>Περιεχόμενα</title></head><body><nav epub:type='toc' id='toc'><h1>Περιεχόμενα</h1><ol>"+links+"</ol></nav></body></html>";
        Entry(zip,"OEBPS/nav.xhtml",nav);
        var id=Guid.NewGuid().ToString("N");
        var opf="<?xml version='1.0' encoding='UTF-8'?><package xmlns='http://www.idpf.org/2007/opf' version='3.0' unique-identifier='bookid'><metadata xmlns:dc='http://purl.org/dc/elements/1.1/'><dc:identifier id='bookid'>urn:uuid:"+id+"</dc:identifier><dc:title>"+H(work.Title)+"</dc:title><dc:creator>"+H(work.AuthorName)+"</dc:creator><dc:language>"+(mode=="English"?"en":"el")+"</dc:language><meta property='dcterms:modified'>"+DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")+"</meta></metadata><manifest><item id='cover' href='cover.png' media-type='image/png' properties='cover-image'/><item id='backcover' href='backcover.png' media-type='image/png'/><item id='text' href='book.xhtml' media-type='application/xhtml+xml'/><item id='nav' href='nav.xhtml' media-type='application/xhtml+xml' properties='nav'/></manifest><spine><itemref idref='text'/></spine></package>";
        Entry(zip,"OEBPS/content.opf",opf);
    }
    private static void SaveDocx(WorkRecord work,BookDetail detail,string mode,string path)
    {
        // A minimum-valid OOXML Word package (no third-party dependency or online requirement).
        using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
        Entry(zip,"[Content_Types].xml","<?xml version='1.0' encoding='UTF-8'?><Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/word/document.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml'/><Override PartName='/word/header1.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml'/><Override PartName='/word/footer1.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml'/><Override PartName='/word/styles.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml'/><Override PartName='/word/settings.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml'/></Types>");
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
          "</Relationships>");
        Entry(zip,"word/settings.xml",new XDocument(new XElement(ns+"settings",
          new XElement(ns+"mirrorMargins"),new XElement(ns+"updateFields",new XAttribute(ns+"val","true")))).ToString());
        Entry(zip,"word/styles.xml",new XDocument(new XElement(ns+"styles",new XElement(ns+"docDefaults",
          new XElement(ns+"rPrDefault",new XElement(ns+"rPr",new XElement(ns+"rFonts",new XAttribute(ns+"ascii","Georgia"),new XAttribute(ns+"hAnsi","Georgia"),new XAttribute(ns+"cs","Georgia")),new XElement(ns+"sz",new XAttribute(ns+"val","21")))),
          new XElement(ns+"pPrDefault",new XElement(ns+"pPr",new XElement(ns+"spacing",new XAttribute(ns+"after","80"),new XAttribute(ns+"line","341"),new XAttribute(ns+"lineRule","auto"))))))).ToString());
        Entry(zip,"word/header1.xml",new XDocument(new XElement(ns+"hdr",
          new XElement(ns+"p",new XElement(ns+"pPr",new XElement(ns+"jc",new XAttribute(ns+"val","center"))),
           new XElement(ns+"r",new XElement(ns+"t",GreekTypography.UpperTitle(work.AuthorName)+" | "+GreekTypography.UpperTitle(work.Title)))))).ToString());
        Entry(zip,"word/footer1.xml",new XDocument(new XElement(ns+"ftr",
          new XElement(ns+"p",new XElement(ns+"pPr",new XElement(ns+"jc",new XAttribute(ns+"val","center"))),
           new XElement(ns+"fldSimple",new XAttribute(ns+"instr","PAGE"),
            new XElement(ns+"r",new XElement(ns+"t","1")))))).ToString());
        XElement paragraph(string t)=>new(ns+"p",new XElement(ns+"r",new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),t)));
        var body=new XElement(ns+"body",paragraph(GreekTypography.UpperTitle(work.AuthorName)),paragraph(GreekTypography.UpperTitle(work.Title)));
        body.Add(paragraph($"Διαθέσιμες ενότητες: {Entries(detail,mode).Count}/{detail.Sections.Count}"));
        if(!string.IsNullOrWhiteSpace(detail.EditorialNote)){body.Add(paragraph("ΕΚΔΟΤΙΚΗ ΕΙΣΑΓΩΓΗ"));body.Add(paragraph(detail.EditorialNote));}
        body.Add(paragraph("ΠΕΡΙΕΧΟΜΕΝΑ"));
        var contents=Entries(detail,mode);
        foreach(var (index,section,_) in contents)
        {
            var link=new XElement(ns+"hyperlink",new XAttribute(ns+"anchor",$"sec_{index+1:D5}"),
                new XElement(ns+"r",new XElement(ns+"t",ChapterLabel(section,index))));
            body.Add(new XElement(ns+"p",
              new XElement(ns+"pPr",new XElement(ns+"tabs",
                new XElement(ns+"tab",new XAttribute(ns+"val","right"),
                  new XAttribute(ns+"leader","dot"),new XAttribute(ns+"pos","6500")))),
              link,
              new XElement(ns+"r",new XElement(ns+"tab")),
              new XElement(ns+"fldSimple",new XAttribute(ns+"instr",$"PAGEREF sec_{index+1:D5} \\h"),
                new XElement(ns+"r",new XElement(ns+"t","…")))));
        }
        if(contents.Count==0)body.Add(paragraph("Δεν υπάρχουν ενότητες στην επιλεγμένη γλώσσα."));
        foreach(var (index,section,text) in contents)
        {
            var bookmarkId=(index+1).ToString();
            var heading=new XElement(ns+"p",
                new XElement(ns+"bookmarkStart",new XAttribute(ns+"id",bookmarkId),new XAttribute(ns+"name",$"sec_{index+1:D5}")),
                new XElement(ns+"r",new XElement(ns+"t",ChapterLabel(section,index))),
                new XElement(ns+"bookmarkEnd",new XAttribute(ns+"id",bookmarkId)));
            body.Add(heading);
            if(IsParallel(mode))
            {
                body.Add(paragraph("ΑΡΧΑΙΟ ΚΕΙΜΕΝΟ · ΑΡΙΣΤΕΡΗ ΣΕΛΙΔΑ"));
                foreach(var line in section.Ancient.Replace("\r\n","\n").Split('\n'))body.Add(paragraph(line));
                body.Add(new XElement(ns+"p",new XElement(ns+"r",new XElement(ns+"br",new XAttribute(ns+"type","page")))));
                body.Add(paragraph(IsParallelEnglish(mode)?"ENGLISH · RIGHT PAGE":"ΝΕΑ ΕΛΛΗΝΙΚΑ · ΔΕΞΙΑ ΣΕΛΙΔΑ"));
                foreach(var line in Target(section,mode).Replace("\r\n","\n").Split('\n'))body.Add(paragraph(line));
                body.Add(new XElement(ns+"p",new XElement(ns+"r",new XElement(ns+"br",new XAttribute(ns+"type","page")))));
            }
            else foreach(var line in text.Replace("\r\n","\n").Split('\n'))body.Add(paragraph(line));
            if(!string.IsNullOrWhiteSpace(section.Explanation))
            {
                body.Add(paragraph("ΣΗΜΕΙΩΣΕΙΣ – ΕΠΕΞΗΓΗΣΕΙΣ"));
                body.Add(paragraph(section.Explanation));
            }
        }
        body.Add(new XElement(ns+"p",new XElement(ns+"r",
          new XElement(ns+"br",new XAttribute(ns+"type","page")))));
        body.Add(paragraph("ΟΠΙΣΘΟΦΥΛΛΟ"));
        if(detail.BackcoverParagraphs.Count>=2)
          foreach(var para in detail.BackcoverParagraphs.Take(2))body.Add(paragraph(para));
        else body.Add(paragraph("Δεν έχει καταχωριστεί τεκμηριωμένη σύνοψη δύο παραγράφων."));
        // ISO A5 (148 × 210 mm): Word measures in twips. Margins are 19/14 mm mirrored
        // for binding, with a comfortable 17 mm top / 18 mm bottom.
        body.Add(new XElement(ns+"sectPr",
            new XElement(ns+"headerReference",new XAttribute(ns+"type","default"),
              new XAttribute(XNamespace.Get("http://schemas.openxmlformats.org/officeDocument/2006/relationships")+"id","rIdHeader")),
            new XElement(ns+"footerReference",new XAttribute(ns+"type","default"),
              new XAttribute(XNamespace.Get("http://schemas.openxmlformats.org/officeDocument/2006/relationships")+"id","rIdFooter")),
            new XElement(ns+"pgSz",new XAttribute(ns+"w","8391"),new XAttribute(ns+"h","11906")),
            new XElement(ns+"pgMar",new XAttribute(ns+"top","1304"),new XAttribute(ns+"bottom","1191"),
              new XAttribute(ns+"left","1077"),new XAttribute(ns+"right","794"),
              new XAttribute(ns+"header","454"),new XAttribute(ns+"footer","454"),new XAttribute(ns+"gutter","0"))));
        var document=new XDocument(new XDeclaration("1.0","UTF-8","yes"),new XElement(ns+"document",new XAttribute(XNamespace.Xmlns+"w",W),body));
        Entry(zip,"word/document.xml",document.ToString(SaveOptions.DisableFormatting));
    }
}