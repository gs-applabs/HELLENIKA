#!/usr/bin/env python3
"""Independent final-file audit. Run against real Windows-generated samples."""
import argparse
import base64
import csv
import json
import re
import struct
import unicodedata
import zipfile
from pathlib import Path
from xml.etree import ElementTree as ET
from pypdf import PdfReader
import pymupdf

W="{http://schemas.openxmlformats.org/wordprocessingml/2006/main}"
WP="{http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing}"
A="{http://schemas.openxmlformats.org/drawingml/2006/main}"
R="{http://schemas.openxmlformats.org/officeDocument/2006/relationships}"
X="{http://www.w3.org/1999/xhtml}"
def norm(text):
    return "".join(unicodedata.normalize("NFC",text).split())
def png(data):
    assert data.startswith(b"\x89PNG\r\n\x1a\n"),"Not PNG"
    w,h=struct.unpack(">II",data[16:24])
    assert abs(w/h-148/210)<.002 and w>=1100 and h>=1550,(w,h)
    return w,h
def cover_pixels(data):
    pixmap=pymupdf.Pixmap(data)
    return pixmap.width,pixmap.height,pixmap.n,pixmap.alpha,pixmap.samples

def validate(folder,sample):
    pages=sample["pages"]
    targets=sample["tocTargets"]
    reader=PdfReader(folder/sample["pdf"],strict=True)
    assert len(reader.pages)==pages
    ids={p.indirect_reference.idnum:i+1 for i,p in enumerate(reader.pages)}
    linked=[]
    texts=[]
    for page in reader.pages:
        assert abs(float(page.mediabox.width)-148*72/25.4)<.02
        assert abs(float(page.mediabox.height)-210*72/25.4)<.02
        img=page["/Resources"]["/XObject"]["/Im0"].get_object()
        assert img["/Subtype"]=="/Image"
        assert len(img.get_data())==img["/Width"]*img["/Height"]*3
        for ref in page.get("/Annots",[]):
            annot=ref.get_object()
            assert annot["/Subtype"]=="/Link"
            d=annot["/Dest"]
            linked.append(ids[d[0].idnum])
            x1,y1,x2,y2=map(float,annot["/Rect"])
            assert 0<=x1<x2<=float(page.mediabox.width)+.001
            assert 0<=y1<y2<=float(page.mediabox.height)+.001
        texts.append(page.extract_text() or "")
    assert linked==targets,(sample["name"],linked,targets)
    assert len(reader.outline)==len(targets)
    assert [reader.get_destination_page_number(d)+1 for d in reader.outline]==targets
    assert norm(sample["probe"]) in norm("".join(texts)),("PDF Unicode text",sample["name"],sample["probe"])
    # A second, real renderer verifies the actual page stream and paints examples.
    with pymupdf.open(folder/sample["pdf"]) as rendered:
        assert len(rendered)==pages
        assert sum(len(p.get_links()) for p in rendered)==len(targets)
        for i in sorted({0,pages-1,targets[0]-1}):
            pix=rendered[i].get_pixmap(matrix=pymupdf.Matrix(1.5,1.5),alpha=False)
            assert len(set(pix.samples[::31]))>8,("Blank rendered PDF page",sample["name"],i+1)
            if sample["name"] in ("hgw-bp-3","synthetic-facing"):
                pix.save(folder/f'{sample["name"]}-page-{i+1}.png')
    with zipfile.ZipFile(folder/sample["docx"]) as z:
        assert z.testzip() is None
        for p in ("word/media/cover.png","word/media/backcover.png"):png(z.read(p))
        root=ET.fromstring(z.read("word/document.xml"))
        anchors=root.findall(".//"+WP+"anchor")
        assert len(anchors)==2
        for a in anchors:
            assert a.find(WP+"positionH").get("relativeFrom")=="page"
            assert a.find(WP+"positionV").get("relativeFrom")=="page"
            assert a.find(WP+"extent").attrib=={"cx":"5328000","cy":"7560000"}
        assert len(root.findall(".//"+W+"sectPr"))==3
        assert len(root.findall(".//"+W+"pageBreakBefore"))==pages-3
        bookmarks={b.get(W+"name") for b in root.findall(".//"+W+"bookmarkStart")}
        links=[b.get(W+"anchor") for b in root.findall(".//"+W+"hyperlink")]
        assert len(links)==len(targets) and set(links)==bookmarks
        fields=[f for f in root.findall(".//"+W+"fldSimple") if f.get(W+"instr","").startswith("PAGEREF ")]
        assert [int("".join(f.itertext())) for f in fields]==targets
        assert norm(sample["probe"]) in norm("".join(t.text or "" for t in root.findall(".//"+W+"t")))
        rels=ET.fromstring(z.read("word/_rels/document.xml.rels"))
        for rel in rels:
            assert "word/"+rel.get("Target") in z.namelist()
        docx_faces=[z.read("word/media/"+n) for n in ("cover.png","backcover.png")]
    with zipfile.ZipFile(folder/sample["epub"]) as z:
        assert z.testzip() is None
        assert z.read("mimetype")==b"application/epub+zip"
        for p in ("OEBPS/cover.png","OEBPS/backcover.png"):png(z.read(p))
        nav=ET.fromstring(z.read("OEBPS/nav.xhtml"))
        book=ET.fromstring(z.read("OEBPS/book.xhtml"))
        ET.fromstring(z.read("OEBPS/content.opf"))
        ids={e.get("id") for e in book.iter() if e.get("id")}
        links=[e.get("href") for e in nav.findall(".//"+X+"a")]
        assert len(links)==len(targets) and all(l.split("#",1)[1] in ids for l in links)
        assert not any(e.get("class")=="backcover-text" for e in book.iter())
        epub_faces=[z.read("OEBPS/"+n) for n in ("cover.png","backcover.png")]
    html=(folder/sample["html"]).read_text(encoding="utf-8")
    assert "@page cover{size:148mm 210mm;margin:0" in html
    assert "class='backcover-text'" not in html
    images=[base64.b64decode(b) for b in re.findall(r"data:image/png;base64,([A-Za-z0-9+/=]+)",html)]
    assert len(images)==2
    for b in images:png(b)
    # PNG encoders may vary metadata or compression without changing the rendered cover.
    for side,docx_face,epub_face,html_face in zip(
            ("front","back"),docx_faces,epub_faces,images,strict=True):
        reference=cover_pixels(docx_face)
        for format_name,cover in (("epub",epub_face),("html",html_face)):
            candidate=cover_pixels(cover)
            if reference==candidate:
                continue
            prefix=folder/f'{sample["name"]}-{side}-comparison'
            prefix.with_suffix(".docx.png").write_bytes(docx_face)
            prefix.with_suffix(f".{format_name}.png").write_bytes(cover)
            first_difference=next((i for i,(x,y) in enumerate(zip(reference[-1],candidate[-1])) if x!=y),None)
            raise AssertionError(("Cover pixels differ",sample["name"],side,format_name,
                                  reference[:-1],candidate[:-1],"first differing byte",first_difference))
    return {"sample":sample["name"],"pages":pages,"active_pdf_links":len(linked),
            "unicode_text":True,"pdf_rendered":True,"docx_cover_package":True,
            "docx_shared_page_plan":True,"epub_navigation":True,"same_cover_png":True}
def main():
    p=argparse.ArgumentParser()
    p.add_argument("folder",type=Path)
    a=p.parse_args()
    audit=json.loads((a.folder/"visual-audit.json").read_text(encoding="utf-8"))
    with (a.folder/"faces.csv").open(encoding="utf-8-sig",newline="") as f:faces=list(csv.DictReader(f))
    assert len(faces)==len({r["work_id"] for r in faces})==audit["works"]==4067
    assert sum(r["front_rendered"]==r["back_rendered"]=="1" for r in faces)==audit["facesRenderedBoth"]==4067
    assert audit["failures"]==0
    volumes=json.loads((a.folder/"thucydides-faces.json").read_text(encoding="utf-8"))
    assert [v["volume"] for v in volumes]==list(range(1,9))
    for volume in volumes:
        assert volume["workId"]==f'dny-aa-{volume["volume"]}' and volume["sections"]>0
        for side in ("front","back"):
            face=volume[side]
            assert face["colors"]>=8 and face["opaqueFraction"]>=0.97
    cleostratus={s["name"]:s for s in audit["samples"] if s["workId"] in ("bdq-aa","bdq-ab")}
    assert set(cleostratus)=={f"{wid}-{i}" for wid in ("bdq-aa","bdq-ab") for i in range(5)}
    for sample in cleostratus.values():
        assert len(sample["tocTargets"])==(5 if sample["workId"]=="bdq-aa" else 4)
    for wid in ("bdq-aa","bdq-ab"):
        row=next(r for r in faces if r["work_id"]==wid)
        assert row["front_rendered"]==row["back_rendered"]==row["has_two_paragraphs"]=="1"
    hesiod=json.loads((a.folder/"hesiod-faces.json").read_text(encoding="utf-8"))
    totals={"aau-aa":8,"aau-ab":13,"aau-ac":26,"aau-ad":3,"aau-ae":31,"aau-af":10,"aau-ag":32}
    assert len(hesiod)==len(totals)==7
    assert {v["workId"]:v["total"] for v in hesiod}==totals
    samples={s["name"]:s for s in audit["samples"] if s["name"].startswith("hesiod-")}
    assert set(samples)=={f"hesiod-{wid}-{i}" for wid in totals for i in range(5)}
    for v in hesiod:
        wid=v["workId"]
        assert 0<v["greek"]<=v["total"] and 0<v["english"]<=v["total"]
        for side in ("front","back"):
            face=v[side]
            assert face["colors"]>=8 and face["opaqueFraction"]>=0.97 and not face["outsidePage"]
        row=next(r for r in faces if r["work_id"]==wid)
        assert row["front_rendered"]==row["back_rendered"]==row["has_two_paragraphs"]=="1"
        for i,count in enumerate((v["total"],v["greek"],v["english"],v["greek"],v["english"])):
            sample=samples[f"hesiod-{wid}-{i}"]
            assert sample["workId"]==wid and len(sample["tocTargets"])==count
    results=[validate(a.folder,s) for s in audit["samples"]]
    result={"status":"PASS","pass":audit["translationPass"],"work_faces":4067,"thucydides_faces":2*len(volumes),"final_samples":results,
            "scope":"Actual PDF parsed and rendered; OOXML and EPUB structural tests; Microsoft Word physical repagination and full individual books not certified."}
    (a.folder/"artifact-validation.json").write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(result,ensure_ascii=False))
if __name__=="__main__":main()
