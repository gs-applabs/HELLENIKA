"""Produce A5 WebP cover candidates from existing, source-linked HELLENIKA art.

Never replaces canonical artwork or uses genre-only imagery as an individual
scene. All candidates require visual review and runtime/export certification.
"""
import csv, hashlib, io, json, pathlib, re, unicodedata, zipfile
from PIL import Image, ImageDraw, ImageFont, ImageOps

ROOT = pathlib.Path(__file__).resolve().parents[1]
ART = ROOT / "docs/art"
OUT = ROOT / "artwork-candidates/active-authors"
INVENTORY = ROOT / "data/library-audit/P860/1106ed376223/works.csv"
CORPUS = ROOT / "Hellenika.Desktop.Wpf/Data/hellenika-content.zip"
FONT_DIR = pathlib.Path("/usr/share/fonts/truetype/dejavu")
BG = "#263A40"
GOLD = "#E6CD96"
IVORY = "#F3E9D7"
W,H = 1480,2100

def font(size,bold=False):
    return ImageFont.truetype(str(FONT_DIR / ("DejaVuSerif-Bold.ttf" if bold else "DejaVuSerif.ttf")),size)

def upper(s):
    return "".join(c for c in unicodedata.normalize("NFD",s.upper()) if not unicodedata.combining(c))

def lines(draw,text,f,width):
    result=[]; line=""
    for word in text.split():
        trial=(line+" "+word).strip()
        if draw.textlength(trial,font=f)>width:
            if not line: raise ValueError("Unbreakable text")
            result.append(line); line=word
            if draw.textlength(line,font=f)>width: raise ValueError("Unbreakable word")
        else: line=trial
    if line: result.append(line)
    return result

def centered(draw,text,top,height,width,size,bold=False):
    for n in range(size,29,-1):
        f=font(n,bold)
        try: ls=lines(draw,text,f,width)
        except ValueError: continue
        step=int(n*1.25)
        if len(ls)*step<=height:
            y=top+(height-len(ls)*step)//2
            for line in ls:
                draw.text((W//2,y),line,font=f,fill=GOLD,anchor="mt")
                y+=step
            return
    raise ValueError("Title does not fit")

def image_from(z,path):
    if not path.startswith("art/"): raise ValueError("Invalid source image path")
    data=z.read(path)
    im=Image.open(io.BytesIO(data)); im.load()
    return im.convert("RGBA"),hashlib.sha256(data).hexdigest()

def paste(canvas,im,rect):
    x,y,w,h=rect
    scaled=ImageOps.contain(im,(w,h),Image.Resampling.LANCZOS)
    canvas.paste(scaled,(x+(w-scaled.width)//2,y+(h-scaled.height)//2),scaled)

def front(row,seal,portrait,scene):
    im=Image.new("RGB",(W,H),BG); d=ImageDraw.Draw(im)
    paste(im,seal,(0,65,W,125))
    centered(d,"ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ",205,72,1320,38)
    centered(d,upper(row["author"]),295,100,1320,62,True)
    centered(d,upper(row["title"]),405,210,1320,88,True)
    paste(im,portrait,(0,635,W,240))
    d.rectangle((92,900,W-92,H-170),outline="#C6AD81",width=3)
    paste(im,scene,(105,915,W-210,H-1100))
    caption="ΕΙΔΙΚΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ" if row["illustration_kind"]=="SPECIFIC" else "ΘΕΜΑΤΙΚΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ"
    centered(d,caption,H-145,85,1300,30)
    return im

def back(row,seal,paragraphs):
    im=Image.new("RGB",(W,H),BG); d=ImageDraw.Draw(im)
    paste(im,seal,(0,75,W,135))
    centered(d,upper(row["author"]),240,120,1280,56)
    centered(d,upper(row["title"]),370,180,1280,54,True)
    d.line((160,575,W-160,575),fill=GOLD,width=3)
    for n in range(45,34,-1):
        f=font(n); step=int(n*1.46); gap=step
        try: blocks=[lines(d,p,f,W-320) for p in paragraphs]
        except ValueError: continue
        if sum(len(b)*step for b in blocks)+gap<=H-780:
            y=650
            for block in blocks:
                for line in block:
                    d.text((160,y),line,font=f,fill=IVORY,anchor="lt")
                    y+=step
                y+=gap
            return im
    raise ValueError("Two-paragraph text does not fit without reducing type below 35 px")

def encode(im):
    stream=io.BytesIO(); im.save(stream,"WEBP",quality=95,method=6)
    data=stream.getvalue()
    with Image.open(io.BytesIO(data)) as decoded:
        decoded.load()
        if decoded.format!="WEBP" or decoded.size!=(W,H): raise ValueError("Invalid encoded face")
    return data

def main():
    with INVENTORY.open(encoding="utf-8-sig",newline="") as f:
        rows={r["work_id"]:r for r in csv.DictReader(f)}
    target={k for k in rows if k.startswith(("emo-","aau-"))}
    editor=ROOT/"Hellenika.Desktop.Wpf/Editorial"
    selected=[p for p in sorted(editor.glob("backcovers-E*.json")) if re.search(r"backcovers-E-(?:BIL|BDQ|CTE)|backcovers-E0(?:5[6-9]|6[0-9]|7[0-5])-EP",p.name)]
    for p in selected: target.update(json.loads(p.read_text(encoding="utf-8"))["entries"])
    OUT.mkdir(parents=True,exist_ok=True)
    records=[]; generated=0; face_hashes=set()
    with zipfile.ZipFile(CORPUS) as z:
        catalog=json.loads(z.read("catalog.json"))
        works={x["id"]:x for x in catalog["works"]}
        summaries={}
        def version(n):
            m=re.search(r"v(\d+)\.(\d+)",n)
            return (int(m[1]),int(m[2]),n) if m else (0,0,n)
        for name in sorted((n for n in z.namelist() if n.startswith("editorial/backcovers-v") and n.endswith(".json")),key=version):
            for wid,v in json.loads(z.read(name)).get("entries",{}).items():
                paras=v.get("paragraphs",[])
                if len(paras)==2 and all(isinstance(p,str) and p.strip() for p in paras):
                    summaries[wid]=(name,paras)
        for p in sorted(editor.glob("backcovers-E*.json")):
            for wid,v in json.loads(p.read_text(encoding="utf-8")).get("entries",{}).items():
                if wid not in target: continue
                work=works[wid]
                if v["author_id"]!=work["author"] or v["bundle"]!=work["bundle"]: raise ValueError("Mismatched source "+wid)
                paras=v["paragraphs"]
                if len(paras)==2 and all(isinstance(x,str) and x.strip() for x in paras):
                    summaries.setdefault(wid,(str(p.relative_to(ROOT)),paras))
        for wid in sorted(target):
            row=rows[wid]; work=works[wid]
            if row["bundle"]!=work["bundle"] or row["author_id"]!=work["author"]:
                raise ValueError("Inventory identity mismatch "+wid)
            record={"work_id":wid,"author":row["author"],"title":row["title"],"illustration_kind":row["illustration_kind"],"illustration_asset":row["illustration_asset"]}
            records.append(record)
            faces=[ART/(wid+"-cover.webp"),ART/(wid+"-back-cover.webp")]
            if all(p.is_file() for p in faces):
                record["status"]="EXISTING_PAIR_NOT_REPLACED"; continue
            if any(p.exists() for p in faces):
                record["status"]="PARTIAL_PAIR_REQUIRES_RECONCILIATION"; continue
            if row["illustration_kind"] not in ("SPECIFIC","THEMATIC"):
                record["status"]="NEEDS_NEW_WORK_RELATED_ILLUSTRATION"; continue
            if wid not in summaries:
                record["status"]="NEEDS_TWO_PARAGRAPH_SYNOPSIS"; continue
            try:
                source,paras=summaries[wid]
                seal,seal_hash=image_from(z,row["seal_asset"])
                portrait,portrait_hash=image_from(z,row["portrait_asset"])
                scene,scene_hash=image_from(z,row["illustration_asset"])
                a,b=encode(front(row,seal,portrait,scene)),encode(back(row,seal,paras))
                hashes=[hashlib.sha256(x).hexdigest() for x in (a,b)]
                if len(set(hashes))!=2 or set(hashes)&face_hashes: raise ValueError("Duplicate encoded face")
                face_hashes.update(hashes)
                for data,p in zip((a,b),faces):
                    (OUT/p.name).write_bytes(data)
                record.update(status="CANDIDATE_RENDERED_REVIEW_PENDING",synopsis_source=source,synopsis_sha256=hashlib.sha256("\n\n".join(paras).encode()).hexdigest(),source_art_sha256=scene_hash,seal_sha256=seal_hash,portrait_sha256=portrait_hash,face_sha256=hashes,dimensions=[W,H])
                generated+=1
            except (ValueError,OSError,KeyError) as e:
                record.update(status="CANDIDATE_FAILED",error=str(e))
    manifest={"scope":"AES, HES, BDQ, CTE, BIL01-05, EP01-16; current known selected works, not full author bibliographies","inventory":str(INVENTORY.relative_to(ROOT)),"selected":len(records),"rendered_candidates":generated,"individual_certification":0,"records":records}
    (OUT/"manifest.json").write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in manifest.items() if k!="records"},ensure_ascii=False))
    if generated==0: raise SystemExit("No new candidate rendered")

if __name__=="__main__": main()
