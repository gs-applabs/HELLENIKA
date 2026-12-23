using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Portable A5 PDF from the actual WPF page plan, no installed printer.
/// The visible page is lossless at 192 DPI (300 DPI for both cover faces); a Unicode text layer and internal
/// destinations are generated from the same laid-out visuals. No font files
/// are redistributed. Text selection geometry is approximate.</summary>
public static class DirectPdfExport
{
    private const double Scale=72.0/96.0;
    private const double Dpi=192;
    private static string N(double n)=>n.ToString("0.#####",CultureInfo.InvariantCulture);
    private static string Hex(string text)=>Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text));
    private static string PdfText(string text)=>"<FEFF"+Hex(text)+">";
    private static byte[] Ascii(string text)=>Encoding.ASCII.GetBytes(text);

    public static void Save(FixedDocument doc,string title,string path)=>
        SaveCore(doc,title,path,false,null,CancellationToken.None).GetAwaiter().GetResult();

    public static Task SaveAsync(FixedDocument doc,string title,string path,Action<int,int>? progress,CancellationToken cancel)=>
        SaveCore(doc,title,path,true,progress,cancel);

    private static async Task SaveCore(FixedDocument doc,string title,string path,bool responsive,Action<int,int>? progress,CancellationToken cancel)
    {
        string full=Path.GetFullPath(path),temp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            await Write(doc,title,temp,responsive,progress,cancel);
            cancel.ThrowIfCancellationRequested();File.Move(temp,full,true);
        }
        finally { if(File.Exists(temp))File.Delete(temp); }
    }

    private sealed class Writer(Stream stream)
    {
        private readonly List<long> offsets=[0];
        public int Reserve(){offsets.Add(0);return offsets.Count-1;}
        private void Put(string s)=>stream.Write(Ascii(s));
        public void Start(){Put("%PDF-1.7\n%");stream.Write(new byte[]{0xE2,0xE3,0xCF,0xD3,10});}
        private void Begin(int id)
        {
            if(id<=0||id>=offsets.Count||offsets[id]!=0)throw new InvalidDataException("PDF object identity.");
            offsets[id]=stream.Position;Put($"{id} 0 obj\n");
        }
        public void Obj(int id,string content){Begin(id);Put(content+"\nendobj\n");}
        public void Data(int id,string dictionary,byte[] bytes)
        {
            Begin(id);Put($"<< {dictionary} /Length {bytes.Length} >>\nstream\n");
            stream.Write(bytes);Put("\nendstream\nendobj\n");
        }
        public void Finish(int root,int info)
        {
            long xref=stream.Position;
            if(xref>9_999_999_999L||offsets.Skip(1).Any(x=>x<=0||x>9_999_999_999L))
                throw new InvalidDataException("PDF exceeds classic cross-reference limits.");
            Put($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
            foreach(long offset in offsets.Skip(1))Put(offset.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
            Put($"trailer\n<< /Size {offsets.Count} /Root {root} 0 R /Info {info} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        }
    }

    private sealed record TextItem(string Text,Rect Bounds,double FontSize);
    private sealed record LinkItem(string Label,Rect Bounds,int Target);
    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        yield return node;
        if(node is UIElement e&&e.Visibility!=Visibility.Visible)yield break;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var child in Descendants(VisualTreeHelper.GetChild(node,i)))yield return child;
    }
    private static Rect Bounds(FrameworkElement element,FixedPage page)=>
        element.TransformToAncestor(page).TransformBounds(new Rect(new Point(),element.RenderSize));

    private static List<TextItem> TextItems(FixedPage page)
    {
        var items=new List<TextItem>();
        foreach(var element in Descendants(page).OfType<TextBlock>())
        {
            if(element.Visibility!=Visibility.Visible||string.IsNullOrWhiteSpace(element.Text))continue;
            var bounds=Bounds(element,page);
            if(bounds.Width>0&&bounds.Height>0)
                items.Add(new TextItem(element.Text,bounds,element.FontSize));
        }
        return items;
    }
    private static List<LinkItem> Links(FixedPage page)
    {
        var items=new List<LinkItem>();
        foreach(var button in page.Children.OfType<Button>())
        {
            if(button.Tag is not A5BookPrintService.TocTarget t)continue;
            var label=(button.Content as Grid)?.Children.OfType<TextBlock>().FirstOrDefault()?.Text??"";
            items.Add(new LinkItem(label,Bounds(button,page),t.PageNumber));
        }
        return items;
    }
    private static byte[] Compress(byte[] data)
    {
        using var buffer=new MemoryStream();
        using(var z=new ZLibStream(buffer,CompressionLevel.Optimal,true))z.Write(data);
        return buffer.ToArray();
    }
    private static (byte[] bytes,int width,int height) Render(FixedPage page)
    {
        var size=new Size(A5BookPrintService.Width,A5BookPrintService.Height);
        page.Measure(size);page.Arrange(new Rect(new Point(),size));page.UpdateLayout();
        double dpi=page.Tag is "cover" or "backcover"?300:Dpi;
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(size.Width*dpi/96),(int)Math.Ceiling(size.Height*dpi/96),dpi,dpi,PixelFormats.Pbgra32);
        bitmap.Render(page);
        var rgb=new FormatConvertedBitmap(bitmap,PixelFormats.Rgb24,null,0);
        int stride=checked(rgb.PixelWidth*3);
        byte[] pixels=new byte[checked(stride*rgb.PixelHeight)];
        rgb.CopyPixels(pixels,stride,0);
        return (Compress(pixels),rgb.PixelWidth,rgb.PixelHeight);
    }

    // Empty Type3 glyphs retain Unicode text without drawing over the exact
    // rendered page. ToUnicode maps every byte to its original Unicode scalar.
    private sealed record FontMap(int ObjectId,Dictionary<int,int> Codes);
    private static List<FontMap> Fonts(Writer pdf,List<TextItem> items,int emptyGlyph)
    {
        var scalars=items.SelectMany(t=>t.Text.EnumerateRunes().Select(r=>r.Value))
            .Where(n=>n!=10&&n!=13).Distinct().Order().ToArray();
        var fonts=new List<FontMap>();
        foreach(var part in scalars.Chunk(255))
        {
            var codes=part.Select((value,i)=>(value,code:i+1)).ToDictionary(x=>x.value,x=>x.code);
            int cmap=pdf.Reserve(),font=pdf.Reserve();
            var mapping=new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n/CMapName /HellenikaUnicode def\n/CMapType 2 def\n1 begincodespacerange\n<01> <FF>\nendcodespacerange\n");
            foreach(var group in codes.Chunk(100))
            {
                mapping.Append(group.Length).Append(" beginbfchar\n");
                foreach(var pair in group)
                    mapping.Append('<').Append(pair.Value.ToString("X2",CultureInfo.InvariantCulture)).Append("> <").Append(Hex(new Rune(pair.Key).ToString())).Append(">\n");
                mapping.Append("endbfchar\n");
            }
            mapping.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n");
            pdf.Data(cmap,"",Ascii(mapping.ToString()));
            string names=string.Join(" ",Enumerable.Range(1,part.Length).Select(i=>"/g"+i));
            string procs=string.Join(" ",Enumerable.Range(1,part.Length).Select(i=>$"/g{i} {emptyGlyph} 0 R"));
            string widths=string.Join(" ",Enumerable.Repeat("500",part.Length));
            pdf.Obj(font,$"<< /Type /Font /Subtype /Type3 /FontBBox [0 0 500 1000] /FontMatrix [0.001 0 0 0.001 0 0] /CharProcs << {procs} >> /Encoding << /Type /Encoding /Differences [1 {names}] >> /FirstChar 1 /LastChar {part.Length} /Widths [{widths}] /Resources << >> /ToUnicode {cmap} 0 R >>");
            fonts.Add(new FontMap(font,codes));
        }
        return fonts;
    }
    private static string Layer(List<TextItem> items,List<FontMap> fonts,double height)
    {
        var map=new Dictionary<int,(int font,int code)>();
        for(int i=0;i<fonts.Count;i++)
            foreach(var code in fonts[i].Codes)map[code.Key]=(i,code.Value);
        var text=new StringBuilder();
        foreach(var item in items)
        {
            string[] lines=item.Text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            double top=height-item.Bounds.Top*Scale;
            double size=Math.Max(4,Math.Min(item.FontSize*Scale,item.Bounds.Height*Scale/Math.Max(1,lines.Length)));
            double leading=Math.Max(size,Math.Min(size*1.42,item.Bounds.Height*Scale/Math.Max(1,lines.Length)));
            for(int j=0;j<lines.Length;j++)
            {
                var runes=lines[j].EnumerateRunes().ToArray();
                if(runes.Length==0)continue;
                double horizontal=Math.Min(100,Math.Max(1,item.Bounds.Width*Scale/(runes.Length*size*0.5)*100));
                text.Append("BT 3 Tr ").Append(N(horizontal)).Append(" Tz 1 0 0 1 ").Append(N(item.Bounds.Left*Scale)).Append(' ').Append(N(top-size-j*leading)).Append(" Tm\n");
                int current=-1;
                var encoded=new StringBuilder();
                void Flush(){if(encoded.Length>0){text.Append('<').Append(encoded).Append("> Tj\n");encoded.Clear();}}
                foreach(var rune in runes)
                {
                    if(!map.TryGetValue(rune.Value,out var token))continue;
                    if(token.font!=current)
                    {
                        Flush();current=token.font;text.Append("/F").Append(current).Append(' ').Append(N(size)).Append(" Tf\n");
                    }
                    encoded.Append(token.code.ToString("X2",CultureInfo.InvariantCulture));
                }
                Flush();text.Append("ET\n");
            }
        }
        return text.ToString();
    }

    private static async Task Write(FixedDocument doc,string title,string path,bool responsive,Action<int,int>? progress,CancellationToken cancel)
    {
        if(doc.Pages.Count<1)throw new InvalidDataException("Empty PDF.");
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        var pdf=new Writer(stream);pdf.Start();
        int root=pdf.Reserve(),pages=pdf.Reserve(),info=pdf.Reserve(),emptyGlyph=pdf.Reserve(),outlines=pdf.Reserve();
        var ids=Enumerable.Range(0,doc.Pages.Count).Select(_=>pdf.Reserve()).ToArray();
        var outlineEntries=new List<(string label,int target)>();
        double width=A5BookPrintService.Width*Scale,height=A5BookPrintService.Height*Scale;
        pdf.Data(emptyGlyph,"",Ascii("500 0 d0\n"));
        for(int i=0;i<ids.Length;i++)
        {
            cancel.ThrowIfCancellationRequested();
            var page=doc.Pages[i].Child??throw new InvalidDataException("Missing fixed page.");
            var image=Render(page);
            var items=TextItems(page);
            var links=Links(page);
            int imageId=pdf.Reserve(),contentId=pdf.Reserve();
            pdf.Data(imageId,$"/Type /XObject /Subtype /Image /Width {image.width} /Height {image.height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode",image.bytes);
            var fonts=Fonts(pdf,items,emptyGlyph);
            string resources=string.Join(" ",fonts.Select((f,j)=>$"/F{j} {f.ObjectId} 0 R"));
            string draw=$"q {N(width)} 0 0 {N(height)} 0 0 cm /Im0 Do Q\n"+Layer(items,fonts,height);
            pdf.Data(contentId,"/Filter /FlateDecode",Compress(Ascii(draw)));
            var annotations=new StringBuilder();
            foreach(var link in links)
            {
                if(link.Target<1||link.Target>ids.Length)throw new InvalidDataException("Invalid PDF TOC target.");
                var r=link.Bounds;
                double left=Math.Max(0,r.Left*Scale),bottom=Math.Max(0,height-r.Bottom*Scale),right=Math.Min(width,r.Right*Scale),top=Math.Min(height,height-r.Top*Scale);
                if(right<=left||top<=bottom)throw new InvalidDataException("Invalid PDF link bounds.");
                annotations.Append($"<< /Type /Annot /Subtype /Link /Rect [{N(left)} {N(bottom)} {N(right)} {N(top)}] /Border [0 0 0] /Dest [{ids[link.Target-1]} 0 R /Fit] >> ");
                outlineEntries.Add((link.Label,link.Target));
            }
            pdf.Obj(ids[i],$"<< /Type /Page /Parent {pages} 0 R /MediaBox [0 0 {N(width)} {N(height)}] /Resources << /XObject << /Im0 {imageId} 0 R >> /Font << {resources} >> >> /Contents {contentId} 0 R /Annots [{annotations}] >>");
            progress?.Invoke(i+1,ids.Length);
            if(responsive)await Dispatcher.Yield(DispatcherPriority.Background);
        }
        cancel.ThrowIfCancellationRequested();
        var bookmarks=outlineEntries.Select(_=>pdf.Reserve()).ToArray();
        for(int i=0;i<bookmarks.Length;i++)
        {
            var entry=outlineEntries[i];
            string siblings=(i>0?$"/Prev {bookmarks[i-1]} 0 R ":"")+(i+1<bookmarks.Length?$"/Next {bookmarks[i+1]} 0 R ":"");
            pdf.Obj(bookmarks[i],$"<< /Title {PdfText(entry.label)} /Parent {outlines} 0 R {siblings}/Dest [{ids[entry.target-1]} 0 R /Fit] >>");
        }
        pdf.Obj(outlines,bookmarks.Length==0?"<< /Type /Outlines /Count 0 >>":$"<< /Type /Outlines /First {bookmarks[0]} 0 R /Last {bookmarks[^1]} 0 R /Count {bookmarks.Length} >>");
        pdf.Obj(pages,$"<< /Type /Pages /Count {ids.Length} /Kids [{string.Join(" ",ids.Select(id=>$"{id} 0 R"))}] >>");
        pdf.Obj(root,$"<< /Type /Catalog /Pages {pages} 0 R /Outlines {outlines} 0 R /Lang (el-GR) >>");
        pdf.Obj(info,$"<< /Title {PdfText(title)} /Producer (HELLENIKA A5) >>");
        pdf.Finish(root,info);
    }
}
