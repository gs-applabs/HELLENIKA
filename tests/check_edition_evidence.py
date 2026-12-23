#!/usr/bin/env python3
"""Read back the actual exported fixture, not the C# page model.
Only this writer's classic xref/stream format is supported. Not PDF/A or viewer certification.
"""
import hashlib
import math
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET
import zipfile
import zlib

def need(ok, message):
    if not ok:
        raise ValueError(message)

def inspect_pdf(path, receipt):
    raw = path.read_bytes()
    need(raw.startswith(b"%PDF-1.7\n"), "PDF header")
    match = re.search(rb"startxref\n(\d+)\n%%EOF\n\Z", raw)
    need(match, "Missing PDF footer")
    xref = int(match[1])
    table = re.match(rb"xref\n0 (\d+)\n", raw[xref:])
    need(table, "Invalid cross reference")
    count = int(table[1])
    need(1 < count < 10000, "Invalid object count")
    entries = raw[xref+table.end():].splitlines()[:count]
    need(len(entries) == count and entries[0] == b"0000000000 65535 f ", "Invalid free object")
    offsets = {}
    for number, line in enumerate(entries[1:], 1):
        m = re.fullmatch(rb"(\d{10}) 00000 n ", line)
        need(m, "Malformed object reference")
        offset = int(m[1])
        need(0 < offset < xref and raw[offset:].startswith(f"{number} 0 obj\n".encode()), "Wrong object offset")
        offsets[number] = offset
    ordered = sorted(offsets, key=offsets.get)
    objects = {}
    for i, number in enumerate(ordered):
        start = offsets[number] + len(f"{number} 0 obj\n")
        end = offsets[ordered[i+1]] if i+1 < len(ordered) else xref
        body = raw[start:end]
        need(body.endswith(b"\nendobj\n"), "Object boundary")
        objects[number] = body[:-8]

    def stream(number):
        obj = objects[number]
        marker = obj.index(b"\nstream\n")
        header, data = obj[:marker], obj[marker+8:]
        length = re.search(rb"/Length (\d+)", header)
        need(length, "Missing stream length")
        n = int(length[1])
        need(data[n:] == b"\nendstream", "Wrong stream length")
        return header, zlib.decompress(data[:n]) if b"/FlateDecode" in header else data[:n]

    page_tree = next(v for v in objects.values() if re.search(rb"/Type /Pages\b", v))
    kids = re.search(rb"/Kids \[([^]]+)\]", page_tree)
    need(kids, "Missing page tree")
    pages = [int(x) for x in re.findall(rb"(\d+) 0 R", kids[1])]
    need(len(pages) == receipt["pageCount"] and len(set(pages)) == len(pages), "Page count differs from A5 plan")
    all_text = []
    link_count = 0
    for page_number, page in enumerate(pages, 1):
        obj = objects[page]
        media = re.search(rb"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]", obj)
        need(media and abs(float(media[1])-148*72/25.4)<.05 and abs(float(media[2])-210*72/25.4)<.05, "Incorrect A5 MediaBox")
        img = int(re.search(rb"/Im0 (\d+) 0 R", obj)[1])
        head, pixels = stream(img)
        width = int(re.search(rb"/Width (\d+)", head)[1])
        height = int(re.search(rb"/Height (\d+)", head)[1])
        dpi = 300 if page_number in (1, len(pages)) else 192
        expected = (math.ceil(148*dpi/25.4), math.ceil(210*dpi/25.4))
        need((width, height)==expected and len(pixels)==width*height*3,
             f"Incorrect raster dimensions on page {page_number}: {(width,height)}, expected {expected} at {dpi} DPI")
        if page_number not in receipt["blankPages"]:
            need(min(pixels)<max(pixels), "Unexpected blank raster page")
        else:
            need(pixels==pixels[:3]*(width*height), "Intentional blank leaf contains unexpected marks")
        fonts = {}
        for name, font in re.findall(rb"/(F\d+) (\d+) 0 R", obj):
            cmap_id = int(re.search(rb"/ToUnicode (\d+) 0 R", objects[int(font)])[1])
            _, cmap = stream(cmap_id)
            chars = {}
            for block in re.findall(rb"beginbfchar\n(.*?)endbfchar", cmap, re.S):
                for code, unicode in re.findall(rb"<([0-9A-F]{2})> <([0-9A-F]+)>", block):
                    chars[int(code,16)] = bytes.fromhex(unicode.decode()).decode("utf-16-be")
            fonts[name] = chars
        _, content = stream(int(re.search(rb"/Contents (\d+) 0 R", obj)[1]))
        current = None
        text = []
        for line in content.splitlines():
            if line.startswith(b"BT "):
                text.append("\n")
            font = re.fullmatch(rb"/(F\d+) [\d.]+ Tf", line)
            if font:
                current = fonts[font[1]]
            glyphs = re.fullmatch(rb"<([0-9A-F]+)> Tj", line)
            if glyphs:
                need(current is not None, "Text without active font")
                text.append("".join(current[x] for x in bytes.fromhex(glyphs[1].decode())))
        all_text.append("".join(text))
        for dest in re.findall(rb"/Dest \[(\d+) 0 R /Fit\]", obj):
            need(int(dest) in pages, "Invalid internal PDF link")
            link_count += 1
    need(link_count>0, "No internal TOC links")
    compact = lambda s: re.sub(r"\s+", "", s)
    bib = compact("".join(all_text[i-1] for i in receipt["bibliographyPages"]))
    need("ΒΙΒΛΙΟΓΡΑΦΙΚΕΣΑΝΑΦΟΡΕΣΧΩΡΙΩΝ" in bib, "Bibliography title missing in actual PDF Unicode layer")
    need("HELLENIKA:daw-ah/26" in bib and "HELLENIKA:daw-ah/26,27" not in bib, "Wrong PDF reference scope")
    joined = compact("".join(all_text))
    need("Ἀρχαῖοςλόγος" in joined, "Polytonic text missing")
    need("Χωρίονἄνευμεταφράσεως" not in joined, "Excluded passage leaked")
    return {"pdfPages":len(pages), "internalLinks":link_count, "bibliographyPages":receipt["bibliographyPages"]}

def main(folder):
    receipt = json.loads((folder/"edition-evidence.json").read_text(encoding="utf-8-sig"))
    need(receipt["scope"].startswith("SYNTHETIC CI FIXTURE"), "Wrong evidence scope")
    for item in receipt["files"]:
        path = folder/item["name"]
        need(path.stat().st_size==item["bytes"] and hashlib.sha256(path.read_bytes()).hexdigest()==item["sha256"], "Export digest mismatch")
    result = inspect_pdf(folder/"synthetic-edition.pdf",receipt)
    for extension, part in (("docx","word/document.xml"),("epub","OEBPS/book.xhtml")):
        with zipfile.ZipFile(folder/("synthetic-edition."+extension)) as archive:
            need(archive.testzip() is None, "Damaged "+extension)
            root = ET.fromstring(archive.read(part))
            text = re.sub(r"\s+",""," ".join(root.itertext()))
            need("HELLENIKA:daw-ah/26" in text and "HELLENIKA:daw-ah/26,27" not in text, "Wrong "+extension+" reference scope")
    result["scope"]="SYNTHETIC FIXTURE — structural PDF/text/image readback, not visual acceptance"
    (folder/"readback.json").write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding="utf-8")
    print(json.dumps(result,ensure_ascii=False))
if __name__=="__main__":
    main(Path(sys.argv[1]))
