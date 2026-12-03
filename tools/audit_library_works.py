#!/usr/bin/env python3
"""Read-only, per-work production corpus audit. No change to source or translations."""
import argparse, csv, hashlib, json, re, zipfile
from collections import Counter
from pathlib import Path
from apply_translation_deltas import ROOT, BASE_NAME, stage

def draft(row):
    return "DRAFT" in str(row.get("status", "")).upper() or row.get("requires_philological_review") is True
def pct(n, t):
    return round(100*n/t, 4) if t else None
def phase(n, t):
    return "NO_SOURCE" if not t else "COMPLETE_COVERAGE" if n==t else "PARTIAL" if n else "NOT_STARTED"
def write_json(path, obj):
    path.write_text(json.dumps(obj, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output",type=Path,required=True)
    args=parser.parse_args()
    idxpath=ROOT/"data/translation-deltas/index.json"
    idx=json.loads(idxpath.read_bytes())
    corpus=ROOT/BASE_NAME
    proof=stage(corpus,None,idx,verify_only=True)
    delta={}
    for item in idx["deltas"]:
        delta.setdefault(item["work_id"],set()).update(item["refs"])
    rows=[]
    with zipfile.ZipFile(corpus) as z:
        names=set(z.namelist())
        catalog=json.loads(z.read("catalog.json"))
        covers=json.loads(z.read("cover-designs.json"))
        seal=covers.get("seal",{}).get("file","delphic-epsilon-series.jpg")
        def art(file):
            if not file: return ""
            for candidate in ("art/"+str(Path(file).with_suffix(".webp")), "art/"+file):
                if candidate in names and 0<z.getinfo(candidate).file_size<=16*1024*1024: return candidate
            return ""
        summaries={}
        def version(n):
            m=re.search(r"v(\d+)\.(\d+)",n)
            return (int(m[1]),int(m[2]),n) if m else (0,0,n)
        for n in sorted((n for n in names if n.startswith("editorial/backcovers-v") and n.endswith(".json")),key=version):
            for wid,v in json.loads(z.read(n)).get("entries",{}).items():
                paras=v.get("paragraphs",[])
                if isinstance(paras,list) and len(paras)==2 and all(isinstance(p,str) and p.strip() for p in paras):
                    summaries[wid]=(n,paras)
        # Git-native supplements are loaded in the same order as the offline reader.
        catalogue={w["id"]:w for w in catalog["works"]}
        extra_themes={}
        for path in sorted((ROOT/"Hellenika.Desktop.Wpf/Editorial").glob("backcovers-E*.json")):
            for wid,v in json.loads(path.read_text(encoding="utf-8")).get("entries",{}).items():
                w=catalogue[wid]
                assert v["bundle"]==w["bundle"] and v["author_id"]==w["author"],wid
                paras=v["paragraphs"]
                assert len(paras)==2 and all(isinstance(p,str) and p.strip() for p in paras),wid
                summaries.setdefault(wid,(str(path.relative_to(ROOT)),paras))
                file=v.get("thematic_asset")
                if file and wid not in covers.get("specific",{}) and wid not in covers.get("themes",{}):
                    assert file in [scene.get("file") for scene in covers.get("scenes",{}).values()] and art(file),file
                    extra_themes.setdefault(wid,file)
        fragment_source=None
        editorial_sources={}
        short_candidates=[]
        exact_source_ids={'emo-ai','cbm-ab','cbm-bc','cbm-ar','dny-ab','ffk-az'}
        for w in catalog["works"]:
            wid=w["id"]; aid=w["author"]; title=w.get("title",""); genre=w.get("genre","")
            ed=json.loads(z.read("editions/"+w["bundle"]+".json"))
            sections=ed["sections"]
            source=[s for s in sections if str(s.get("grc","")).strip()]
            greek=ed.get("directGreek",{}).get("sections",{})
            en={str(s.get("ref","")):s for s in ed.get("views",{}).get("en",[])}
            added=delta.get(wid,set())
            elc=enc=eld=end=0
            for s in source:
                ref=str(s["ref"]); blocks=greek.get(ref,[])
                if ref in added:
                    elc+=1; eld+=1
                elif isinstance(blocks,list) and any(str(b.get("text","")).strip() for b in blocks):
                    elc+=1; eld+=int(any(draft(b) for b in blocks))
                e=en.get(ref,s)
                if str(e.get("en","")).strip():
                    enc+=1; end+=int(draft(e))
            total=len(source)
            expected=w["translationCoverage"]
            if (total,elc,enc)!=(expected["el"]["total"],expected["el"]["translated"]+len(added),expected["en"]["translated"]) or total!=expected["en"]["total"]:
                raise ValueError("Coverage differs from runtime catalogue: "+wid)
            portrait=covers.get("portraits",{}).get(aid,{}).get("file")
            kind="SPECIFIC" if wid in covers.get("specific",{}) else "THEMATIC" if wid in covers.get("themes",{}) else "GENRE" if genre in covers.get("genres",{}) else "SERIES_FALLBACK"
            theme=covers.get("specific",{}).get(wid,covers.get("themes",{}).get(wid,covers.get("genres",{}).get(genre,"lyceum")))
            scene=covers.get("scenes",{}).get(theme,{}).get("file") or "lyceum.jpg"
            if wid in extra_themes: kind="THEMATIC"; scene=extra_themes[wid]
            if wid=="hgw-bt": fragment_source={"work_id":wid,"bundle":w["bundle"],"sections":source}
            if wid in exact_source_ids and (elc or enc):
                editorial_sources[wid]={"work_id":wid,"bundle":w["bundle"],"sections":[{"ref":str(x["ref"]),"label":x.get("label",""),"grc":x["grc"],"source_grc_sha256":hashlib.sha256(x["grc"].encode("utf-8")).hexdigest()} for x in source]}
            if total and elc==0:
                word_count=sum(len(re.findall(r"[^\W\d_]+(?:[’'᾽][^\W\d_]+)*", x["grc"], flags=re.UNICODE)) for x in source)
                if word_count:
                    short_candidates.append({"work_id":wid,"bundle":w["bundle"],"author_id":aid,"title":title,"source_sections":total,"word_count_estimate":word_count,"sections":[{"ref":str(x["ref"]),"label":x.get("label",""),"grc":x["grc"],"source_grc_sha256":hashlib.sha256(x["grc"].encode("utf-8")).hexdigest()} for x in source]})
            back=summaries.get(wid)
            row={"work_id":wid,"author_id":aid,"author":catalog["authors"].get(aid,{}).get("name",aid),"title":title,"genre":genre,"bundle":w["bundle"],"original_records":len(sections),"source_sections":total,"el_covered":elc,"el_missing":total-elc,"el_percent":pct(elc,total),"el_phase":phase(elc,total),"el_draft_marked":eld,"en_covered":enc,"en_missing":total-enc,"en_percent":pct(enc,total),"en_phase":phase(enc,total),"en_draft_marked":end,"el_delta_count":len(added),"seal_asset":art(seal),"portrait_kind":"AUTHOR_PORTRAIT" if portrait else "SERIES_SEAL","portrait_asset":art(portrait or seal),"illustration_kind":kind,"illustration_asset":art(scene),"front_assets_present":bool(art(seal) and art(portrait or seal) and art(scene)),"backcover_paragraphs":2 if back else 0,"backcover_source":back[0] if back else "","backcover_phase":"TWO_NONEMPTY_PARAGRAPHS_UNREVIEWED" if back else "MISSING","per_work_render_and_export_certification":"NOT_CERTIFIED_INDIVIDUALLY"}
            rows.append(row)
        asset_files=[n for n in names if n.startswith("art/") and not n.endswith("/")]
    assert len(rows)==len({r["work_id"] for r in rows})==4067
    assert sum(r["el_covered"] for r in rows)==idx["effective_counts"]["el"]
    assert sum(r["en_covered"] for r in rows)==idx["effective_counts"]["en"]
    rows.sort(key=lambda r:(r["author"].casefold(),r["title"].casefold(),r["work_id"]))
    args.output.mkdir(parents=True,exist_ok=False)
    with (args.output/"works.csv").open("w",encoding="utf-8-sig",newline="") as f:
        writer=csv.DictWriter(f,fieldnames=list(rows[0]));writer.writeheader();writer.writerows(rows)
    def aggregate(rs):
        out={"works":len(rs),"original_records":sum(r["original_records"] for r in rs),"source_sections":sum(r["source_sections"] for r in rs)}
        for l in ("el","en"):
            out[l]={"covered":sum(r[l+"_covered"] for r in rs),"missing":sum(r[l+"_missing"] for r in rs),"draft_marked":sum(r[l+"_draft_marked"] for r in rs),"phases":dict(Counter(r[l+"_phase"] for r in rs))}
            out[l]["percent"]=pct(out[l]["covered"],out["source_sections"])
        out.update({"bilingual_complete":sum(r["el_phase"]==r["en_phase"]=="COMPLETE_COVERAGE" for r in rs),"front_assets_present":sum(r["front_assets_present"] for r in rs),"portraits":dict(Counter(r["portrait_kind"] for r in rs)),"illustrations":dict(Counter(r["illustration_kind"] for r in rs)),"missing_seal_assets":sum(not r["seal_asset"] for r in rs),"missing_portrait_assets":sum(not r["portrait_asset"] for r in rs),"missing_scene_assets":sum(not r["illustration_asset"] for r in rs),"two_paragraphs":sum(r["backcover_paragraphs"]==2 for r in rs),"missing_two_paragraphs":sum(r["backcover_paragraphs"]!=2 for r in rs),"individually_render_certified":0})
        return out
    ar=[r for r in rows if r["author_id"]=="hgw"]
    assert sum(r["el_covered"] for r in ar)==idx["effective_counts"]["aristotle_el"]
    assert sum(r["en_covered"] for r in ar)==idx["effective_counts"]["aristotle_en"]
    summary={"pass":proof["pass"],"status":"VERIFIED_DATA_INVENTORY_NOT_VISUAL_CERTIFICATION","base_corpus_sha256":idx["base_corpus_sha256"],"index_sha256":hashlib.sha256(idxpath.read_bytes()).hexdigest(),"library":aggregate(rows),"aristotle":aggregate(ar),"distinct_asset_files":len(asset_files),"scope":"Actual source/translation text, runtime catalogue counts and resolved asset entries; no image decode, synopsis editorial review or per-book rendered file validation."}
    write_json(args.output/"summary.json",summary)
    write_json(args.output/"aristotle.json",ar)
    if fragment_source is not None: write_json(args.output/"hgw-bt-source.json",fragment_source)
    for wid,src in editorial_sources.items(): write_json(args.output/f"{wid}-source.json",src)
    # Publish exact originals of the smallest currently untranslated works.
    # This is a source inventory only; no translation coverage is changed.
    short_candidates.sort(key=lambda x:(x["word_count_estimate"],x["source_sections"],x["work_id"]))
    short_index=[]
    for rank, candidate in enumerate(short_candidates[:100],1):
        filename=f"short-{candidate['work_id']}-source.json"
        write_json(args.output/filename,candidate)
        short_index.append({**{k:v for k,v in candidate.items() if k!="sections"},"rank":rank,"file":filename})
    write_json(args.output/"short-untranslated-index.json",{"status":"SOURCE_ONLY_NOT_TRANSLATED","eligible_works":len(short_candidates),"exported_works":len(short_index),"ranking":"estimated Greek word count, section count, work ID","works":short_index})
    summary["short_untranslated"]={"eligible_works":len(short_candidates),"exported_works":len(short_index)}
    translated=[r for r in rows if r["el_covered"] or r["en_covered"]]
    # Translation coverage affects priority, but every catalogue work can receive a synopsis.
    queue=[r for r in rows if not r["backcover_paragraphs"]]
    queue.sort(key=lambda r:(not (r["el_phase"]=="COMPLETE_COVERAGE" and r["en_phase"]=="COMPLETE_COVERAGE"),not (r["el_covered"] or r["en_covered"]),not r["source_sections"],r["portrait_kind"]!="AUTHOR_PORTRAIT",r["author"].casefold(),r["title"].casefold(),r["work_id"]))
    for offset in range(0,len(queue),50):
        batch=queue[offset:offset+50]
        keys=("work_id","author_id","author","title","genre","bundle","source_sections","el_covered","en_covered","portrait_asset","illustration_kind","illustration_asset")
        write_json(args.output/f"editorial-queue-{offset//50+1:03}.json",[{k:r[k] for k in keys} for r in batch])
    summary["editorial_queue"]={"remaining":len(queue),"shard_size":50,"shards":(len(queue)+49)//50}
    summary["translated_works"]=aggregate(translated)
    write_json(args.output/"summary.json",summary)
    print(json.dumps(summary,ensure_ascii=False))
if __name__=="__main__": main()
