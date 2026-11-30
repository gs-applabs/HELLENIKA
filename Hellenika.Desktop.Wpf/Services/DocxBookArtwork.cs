using System.Xml.Linq;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>OOXML DrawingML pictures positioned on the page, not stretched or
/// cropped into the text margins. Body text remains editable.</summary>
internal static class DocxBookArtwork
{
    internal static readonly XNamespace W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace WP="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
    private static readonly XNamespace A="http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace P="http://schemas.openxmlformats.org/drawingml/2006/picture";

    private static XElement Picture(string relationship,int id,string name,string description,long width,long height)
        =>new(A+"graphic",
            new XElement(A+"graphicData",new XAttribute("uri",P.NamespaceName),
              new XElement(P+"pic",
                new XElement(P+"nvPicPr",
                  new XElement(P+"cNvPr",new XAttribute("id",id),new XAttribute("name",name),new XAttribute("descr",description)),
                  new XElement(P+"cNvPicPr")),
                new XElement(P+"blipFill",new XElement(A+"blip",new XAttribute(R+"embed",relationship)),
                  new XElement(A+"stretch",new XElement(A+"fillRect"))),
                new XElement(P+"spPr",
                  new XElement(A+"xfrm",new XElement(A+"off",new XAttribute("x",0),new XAttribute("y",0)),
                    new XElement(A+"ext",new XAttribute("cx",width),new XAttribute("cy",height))),
                  new XElement(A+"prstGeom",new XAttribute("prst","rect"),new XElement(A+"avLst"))))));
    private static XElement Extent(long width,long height)=>new(WP+"extent",new XAttribute("cx",width),new XAttribute("cy",height));
    private static XElement Effect()=>new(WP+"effectExtent",new XAttribute("l",0),new XAttribute("t",0),new XAttribute("r",0),new XAttribute("b",0));
    private static XElement DocPr(int id,string name,string description)=>new(WP+"docPr",new XAttribute("id",id),new XAttribute("name",name),new XAttribute("descr",description));
    private static XElement Locks()=>new(WP+"cNvGraphicFramePr",new XElement(A+"graphicFrameLocks",new XAttribute("noChangeAspect",1)));
    private static XElement Run(XElement drawing)=>new(W+"r",new XElement(W+"drawing",drawing));
    private static XAttribute Val(string name,object value)=>new(W+name,value);
    internal static XElement Face(string relationship,int id,string name,string description)
    {
        const long width=5328000,height=7560000; // 148 × 210 mm, 36,000 EMU/mm
        var anchor=new XElement(WP+"anchor",
            new XAttribute("distT",0),new XAttribute("distB",0),new XAttribute("distL",0),new XAttribute("distR",0),
            new XAttribute("simplePos",0),new XAttribute("relativeHeight",251658240),
            new XAttribute("behindDoc",0),new XAttribute("locked",0),new XAttribute("layoutInCell",1),new XAttribute("allowOverlap",1),
            new XElement(WP+"simplePos",new XAttribute("x",0),new XAttribute("y",0)),
            new XElement(WP+"positionH",new XAttribute("relativeFrom","page"),new XElement(WP+"posOffset",0)),
            new XElement(WP+"positionV",new XAttribute("relativeFrom","page"),new XElement(WP+"posOffset",0)),
            Extent(width,height),Effect(),new XElement(WP+"wrapNone"),DocPr(id,name,description),Locks(),
            Picture(relationship,id,name,description,width,height));
        return new XElement(W+"p",new XElement(W+"pPr",
            new XElement(W+"spacing",Val("before",0),Val("after",0),Val("line",20),Val("lineRule","exact"))),Run(anchor));
    }
    internal static XElement Seal(string relationship)
    {
        const long size=864000;
        return new XElement(W+"p",new XElement(W+"pPr",new XElement(W+"jc",Val("val","center"))),
            Run(new XElement(WP+"inline",new XAttribute("distT",0),new XAttribute("distB",0),new XAttribute("distL",0),new XAttribute("distR",0),
                Extent(size,size),Effect(),DocPr(3,"Delphic epsilon","Δελφικό Έψιλον"),Locks(),
                Picture(relationship,3,"Delphic epsilon","Δελφικό Έψιλον",size,size))));
    }

    internal static XElement Section(bool body)
    {
        XElement Ref(string element,string type,string id)=>new(W+element,Val("type",type),new XAttribute(R+"id",id));
        var section=new XElement(W+"sectPr",
            Ref("headerReference","default",body?"rIdHeader":"rIdBlankHeader"),
            Ref("footerReference","default",body?"rIdFooter":"rIdBlankFooter"));
        if(body)
        {
            section.Add(Ref("headerReference","first","rIdBlankHeader"),Ref("footerReference","first","rIdBlankFooter"));
        }
        section.Add(new XElement(W+"type",Val("val","nextPage")),
          new XElement(W+"pgSz",Val("w",8391),Val("h",11906)),
          new XElement(W+"pgMar",Val("top",body?1304:0),Val("bottom",body?1191:0),Val("left",body?1077:0),Val("right",body?794:0),
            Val("header",body?454:0),Val("footer",body?454:0),Val("gutter",0)));
        if(body)section.Add(new XElement(W+"titlePg"));
        return section;
    }
    internal static XElement Properties(XElement paragraph)
    {
        var p=paragraph.Element(W+"pPr");
        if(p==null){p=new XElement(W+"pPr");paragraph.AddFirst(p);}
        return p;
    }
    internal static void BreakBefore(XElement paragraph)
    {
        var p=Properties(paragraph);var element=new XElement(W+"pageBreakBefore");
        if(p.Element(W+"pStyle") is {} style)style.AddAfterSelf(element);else p.AddFirst(element);
    }
    internal static void EndSection(XElement paragraph,bool body)=>Properties(paragraph).Add(Section(body));
}
