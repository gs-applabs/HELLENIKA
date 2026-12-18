#!/usr/bin/env python3
"""Build a compact, work-scoped bibliography from explicitly recorded provenance.
Never infer that a cited edition supplied the displayed text, or assign a source
to unrelated works. Historical and consultation sources remain labelled as such.
"""
import argparse
import json
import re
from collections import defaultdict
from pathlib import Path
from urllib.parse import urlsplit

ROOT = Path(__file__).resolve().parents[1]
FOLDERS = (
    "data/source-recovery", "data/editorial-corrections", "data/editorial-reviews",
    "data/editorial-plans", "data/translation-deltas", "data/translation-drafts",
    "data/translation-reviews", "data/english-edition-drafts", "data/english-edition-reviews",
    "data/english-integration-candidates", "data/english-overlays",
    "data/herodotus-editorial-reviews", "data/herodotus-audit", "data/thucydides-audit",
    "data/aristotle-gap-inventory", "data/library-audit", "Hellenika.Desktop.Wpf/Editorial",
)
WORK = re.compile(r"^[a-z]{3}-[a-z]{2}$")
URL = re.compile(r"https?://[^\s<>\"'\\]+")
SOURCE_KEYS = re.compile(r"source|provenance|bibliograph|reference|witness|evidence|citation|parallel|edition|lexicon|url|link", re.I)
SKIP = {"license_url", "licenseUrl", "licence_url", "license", "source_license", "licence", "attribution_url"}

def string(v):
    return v.strip() if isinstance(v,str) else ""

def work_id(v):
    return v if isinstance(v,str) and WORK.fullmatch(v) else None

def urls(v):
    if not isinstance(v,str):
        return []
    out=[]
    for raw in URL.findall(v):
        u=raw.rstrip(".,;:")
        # Preserve balanced parentheses in URLs (e.g. Wikisource titles).
        for left,right in (("(",")"),("[","]"),("{","}")):
            while u.endswith(right) and u.count(right)>u.count(left):
                u=u[:-1]
        try:
            p=urlsplit(u)
            if p.scheme in ("https","http") and p.hostname and not p.username and not p.password and len(u)<=2048:
                out.append(u)
        except ValueError:
            pass
    return out

def find_works(v):
    if isinstance(v,dict):
        result={w for k in ("work_id","workId","work") if (w:=work_id(v.get(k)))}
        if "bundle" in v and (w:=work_id(v.get("id"))):
            result.add(w)
        for k,x in v.items():
            if k in ("works","entries","findings","items"):
                result.update(find_works(x))
            if work_id(k) and isinstance(x,dict):
                result.add(k)
        return result
    if isinstance(v,list):
        return set().union(*(find_works(x) for x in v)) if v else set()
    return set()

def collect(root=ROOT):
    data={}
    unresolved=set()
    files=0
    def add(wid,url,meta,refs,path,preferred=False):
        if not wid:
            unresolved.add((path,url))
            return
        key=(wid,url)
        row=data.setdefault(key,{"work_id":wid,"url":url,"label":"","license":"","license_url":"","credit":"","refs":set(),"records":set(),"kind":"consultation"})
        for field in ("label","license","license_url","credit","kind"):
            val=string(meta.get(field))
            if val and (preferred or not row[field] or (field=="kind" and row[field]=="consultation")):
                row[field]=val
        row["refs"].update(str(x) for x in refs if x is not None and str(x).strip())
        row["records"].add(path)
    def walk(v,path,wid=None,ref=None,context=False,meta=None,key=""):
        if isinstance(v,dict):
            own=next((x for k in ("work_id","workId","work") if (x:=work_id(v.get(k)))),None)
            if own is None and (key=="works" or "bundle" in v):
                own=work_id(v.get("id"))
            if own and own!=wid:
                wid,ref=own,None
            if v.get("ref") is not None and isinstance(v["ref"],(str,int)):
                ref=str(v["ref"])
            this=dict(meta or {}) if context else {}
            if context or any(k in v for k in ("source_url","url","source_references","source_provenance")):
                for dest,keys in {
                    "label":("bibliography","edition","title","label","translator","source_label"),
                    "license":("source_license","license","licence"),
                    "license_url":("license_url","licenseUrl"),
                    "credit":("credit","attribution"),
                    "kind":("kind",)
                }.items():
                    val=next((string(v.get(k)) for k in keys if string(v.get(k))),"")
                    if val and len(val)<=1200:
                        this[dest]=val
            for k,x in v.items():
                if k in SKIP or k in ("work_id","workId","ref","id"):
                    continue
                nested=work_id(k)
                if nested and isinstance(x,dict):
                    walk(x,path,nested,None,False,None,k)
                else:
                    active=bool(SOURCE_KEYS.search(k))
                    # Only carry source context into explicit link/metadata arrays,
                    # not into arbitrary translation or prose fields.
                    if isinstance(x,str):
                        if active or (context and k in ("url","href","link")):
                            for u in urls(x):
                                add(wid,u,this,[ref],path)
                    elif isinstance(x,(dict,list)):
                        walk(x,path,wid,ref,active,this if active else None,k)
        elif isinstance(v,list):
            for x in v:
                walk(x,path,wid,ref,context,meta,key)
        elif context and isinstance(v,str):
            for u in urls(v):
                add(wid,u,meta or {},[ref],path)
    seed_dir=root/"data/source-bibliography"
    for path in sorted(seed_dir.glob("*.json")):
        if path.name=="generated.json": continue
        doc=json.loads(path.read_text(encoding="utf-8-sig"))
        for e in doc["entries"]:
            wid=work_id(e["work_id"])
            if not wid or urls(e["url"])!=[e["url"]]:
                raise ValueError(f"Invalid bibliography seed: {path}")
            add(wid,e["url"],e,e.get("refs",[]),str(path.relative_to(root)),True)
    for folder in FOLDERS:
        for path in sorted((root/folder).rglob("*.json")):
            # Raw duplicate source exports are not bibliography records.
            if folder=="data/library-audit" and path.name.endswith("-source.json"):
                continue
            doc=json.loads(path.read_text(encoding="utf-8-sig"))
            files+=1
            ws=find_works(doc)
            inherited=next(iter(ws)) if len(ws)==1 else None
            walk(doc,str(path.relative_to(root)).replace("\\","/"),inherited)
    rows=[]
    for row in data.values():
        row["refs"]=sorted(row["refs"],key=lambda x:(len(x),x))
        row["records"]=sorted(row["records"])
        row["label"]=row["label"] or (urlsplit(row["url"]).hostname or "Βιβλιογραφική αναφορά")
        rows.append(row)
    rows.sort(key=lambda r:(r["work_id"],r["url"]))
    return {"format":"HELLENIKA work bibliography v1","status":"DOCUMENTED_REFERENCES_NOT_ALL_ACTIVE_TEXT_SOURCES",
            "files_scanned":files,"work_count":len({x["work_id"] for x in rows}),
            "reference_count":len(rows),"unmapped_reference_count":len(unresolved),
            "unmapped":[{"record":p,"url":u} for p,u in sorted(unresolved)],
            "entries":rows}

def self_test():
    import tempfile
    with tempfile.TemporaryDirectory() as t:
        root=Path(t)
        p=root/"data/editorial-reviews";p.mkdir(parents=True)
        (p/"sample.json").write_text(json.dumps({"work_id":"abc-de","source":{"url":"https://example.org/edition","bibliography":"Edition","source_license":"CC BY-SA 4.0"},"entries":[{"ref":"1","source_references":["https://example.org/edition","https://example.org/parallel"]},{"work_id":"xyz-ab","ref":"2","source_url":"https://example.org/other","modern_greek":"https://example.org/not-a-source"}]}),encoding="utf-8")
        (p/"unmapped.json").write_text(json.dumps({"sources":["https://example.org/unmapped"]}),encoding="utf-8")
        result=collect(root)
        rows={(x["work_id"],x["url"]):x for x in result["entries"]}
        assert len(rows)==3 and result["unmapped_reference_count"]==1
        assert rows[("abc-de","https://example.org/edition")]["label"]=="Edition"
        assert rows[("abc-de","https://example.org/edition")]["refs"]==["1"]
        assert rows[("abc-de","https://example.org/edition")]["license"]=="CC BY-SA 4.0"
        assert rows[("xyz-ab","https://example.org/other")]["refs"]==["2"]
        assert ("abc-de","https://example.org/other") not in rows
    assert urls("See https://en.wikisource.org/wiki/Book_(1917).") == ["https://en.wikisource.org/wiki/Book_(1917)"]
    assert urls("(https://example.org/edition)") == ["https://example.org/edition"]
    print("Source bibliography synthetic tests passed.")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--output",type=Path)
    p.add_argument("--self-test",action="store_true")
    args=p.parse_args()
    if args.self_test: self_test()
    if args.output:
        obj=collect()
        args.output.parent.mkdir(parents=True,exist_ok=True)
        args.output.write_text(json.dumps(obj,ensure_ascii=False,separators=(",",":"))+"\n",encoding="utf-8")
        print(json.dumps({k:obj[k] for k in ("files_scanned","work_count","reference_count","unmapped_reference_count")}))
    elif not args.self_test:
        p.error("--output or --self-test required")
