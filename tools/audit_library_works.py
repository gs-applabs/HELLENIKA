#!/usr/bin/env python3
"""Read-only, per-work production corpus audit. No change to source or translations."""
import argparse, csv, hashlib, json, re, zipfile
from collections import Counter, defaultdict
import unicodedata
from pathlib import Path
from apply_translation_deltas import ROOT, BASE_NAME, stage, apply_base_corrections
from english_overlay import active_rows
from reconcile_historical_translations import reconcile

def draft(row):
    return "DRAFT" in str(row.get("status", "")).upper() or row.get("requires_philological_review") is True
def pct(n, t):
    return round(100*n/t, 4) if t else None
def phase(n, t):
    return "NO_SOURCE" if not t else "COMPLETE_COVERAGE" if n==t else "PARTIAL" if n else "NOT_STARTED"
def write_json(path, obj):
    path.write_text(json.dumps(obj, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
def synopsis_author_groups(rows):
    """Stable author-first work queue. A complete author is never split across shards."""
    groups=defaultdict(list)
    for row in rows:
        groups[row["author_id"]].append(row)
    def folded(s):
        return "".join(c for c in unicodedata.normalize("NFD", s.casefold()) if not unicodedata.combining(c))
    result=[]
    for aid, works in groups.items():
        missing=[w for w in works if w["backcover_paragraphs"]!=2]
        if not missing:
            continue
        missing.sort(key=lambda w:(folded(w["title"]),w["work_id"]))
        result.append((aid, works, missing))
    # Prefer authors whose remaining books can all be addressed using available
    # source; finish the whole group rather than rank individual translated works.
    result.sort(key=lambda g:(any(not w["source_sections"] for w in g[2]),
        len(g[2]), folded(g[1][0]["author"]), g[0]))
    return result

def synopsis_shards(groups, target=50):
    batch=[]
    for _, _, missing in groups:
        if batch and len(batch)+len(missing)>target:
            yield batch
            batch=[]
        batch.extend(missing)
    if batch:
        yield batch

def historical_series_inventory(rows, manifest):
    """Classify only explicitly verified later records. Unknown is not ancient."""
    if manifest["policy"]!="ANCIENT_GREEK_LITERATURE_ONLY" or manifest["target_series"]!="Μεσαιωνική Ελληνική Γραμματεία":
        raise ValueError("Unexpected historical scope policy")
    authors=defaultdict(list)
    for row in rows:
        authors[row["author_id"]].append(row)
    later={}
    for entry in manifest["excluded_authors"]:
        aid=entry["author_id"]
        actual={w["work_id"] for w in authors.get(aid,[])}
        expected=set(entry["work_ids"])
        if aid in later or not expected or actual!=expected or len(expected)!=len(entry["work_ids"]):
            raise ValueError("Historical scope inventory mismatch: "+aid)
        later[aid]=entry
    ancient={}
    for entry in manifest.get("verified_ancient_authors",[]):
        aid=entry["author_id"]
        actual={w["work_id"] for w in authors.get(aid,[])}
        checked={w["work_id"] for w in entry["verified_ancient_works"]}
        if aid in ancient or aid in later or not actual or actual!=set(entry["catalogue_work_ids"]) or not checked<=actual:
            raise ValueError("Ancient identity/work inventory mismatch: "+aid)
        if len(checked)!=len(entry["verified_ancient_works"]):
            raise ValueError("Duplicate verified ancient work: "+aid)
        ancient[aid]=entry
    groups=[]
    for aid, works in authors.items():
        known=later.get(aid)
        old=ancient.get(aid)
        checked={w["work_id"] for w in old["verified_ancient_works"]} if old else set()
        groups.append({
            "author_id":aid,"author":works[0]["author"],
            "status":"VERIFIED_LATER" if known else "VERIFIED_ANCIENT_AUTHOR" if old else "HISTORICAL_REVIEW_REQUIRED",
            "series":"Μεσαιωνική Ελληνική Γραμματεία" if known else "Αρχαία Ελληνική Γραμματεία" if old else None,
            "verified_ancient_work_ids":sorted(checked),
            "period":known["period"] if known else old["period"] if old else None,
            "evidence":known["evidence"] if known else old["author_evidence"] if old else None,
            "work_ids":sorted(w["work_id"] for w in works),
            "missing_synopses":sum(w["backcover_paragraphs"]!=2 for w in works)
        })
    groups.sort(key=lambda g:(g["status"]!="VERIFIED_LATER",g["author"].casefold(),g["author_id"]))
    return groups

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
    # Reconstruct the exact additional SHORT cohort discovered at P569.
    # This fixed baseline is intentionally independent of later coverage changes.
    prior_roots = (
        "P223/1b11d7b93cb7", "P243/5432d817e1a4", "P243/e57724c1d715",
        "P245/e50a5e3af066", "P283/ca39c67e9c8b", "P298/cd9b816b0acd",
        "P340/db437ff2d348", "P341/640cabc862c6", "P369/c54f1fdd2871",
    )
    prior_ids = set()
    for snapshot in prior_roots:
        for name in ("short-untranslated-index.json", "short-next-untranslated-index.json"):
            prior_ids.update(w["work_id"] for w in json.loads(
                (ROOT/"data/library-audit"/snapshot/name).read_text(encoding="utf-8"))["works"])
    assert len(prior_ids)==407, "SHORT historic catalogue union changed"
    indexed_p569 = {d["work_id"] for d in idx["deltas"] if d["pass"] <= 569}
    with (ROOT/"data/library-audit"/prior_roots[-1]/"works.csv").open(
        encoding="utf-8-sig", newline="") as f:
        extra_baseline = {w["work_id"]: int(w["source_sections"]) for w in csv.DictReader(f)
            if 0 < int(w["source_sections"]) <= 10 and int(w["el_covered"]) == 0
            and w["work_id"] not in prior_ids and w["work_id"] not in indexed_p569}
    assert len(extra_baseline)==483 and sum(extra_baseline.values())==2474, "SHORT-034 baseline changed"
    extra_ranked = []
    remaining_short_gaps = []
    def greek_token_count(text):
        # Count Greek-containing source tokens, not reconstructed lexical words.
        # Remove explicit layout/editorial markers; retain Greek within restoration brackets.
        text = re.sub(r"\[(?:ln_|spk_|para|Break in Text|Partial Letter)[^\]]*\]", "", text)
        return sum(any("\u0370" <= c <= "\u03ff" or "\u1f00" <= c <= "\u1fff" for c in token)
            for token in re.findall(r"[^\W\d_]+(?:[’'᾽][^\W\d_]+)*", text, flags=re.UNICODE))
    rows=[]
    with zipfile.ZipFile(corpus) as z:
        names=set(z.namelist())
        catalog=json.loads(z.read("catalog.json"))
        english_overlays=active_rows(z, catalog, idx["base_corpus_sha256"])
        args.output.mkdir(parents=True,exist_ok=False)
        reconcile(z, catalog, idx["base_corpus_sha256"], args.output, idx, english_overlays)
        base_doc=json.loads((ROOT/"data/editorial-corrections/HES-05-base.json").read_text(encoding="utf-8"))
        base_works={w["id"]:w for w in catalog["works"]}
        base_names={"editions/"+base_works[e["work_id"]]["bundle"]+".json" for e in base_doc["entries"]}
        base_originals={name:json.loads(z.read(name)) for name in base_names}
        import copy
        base_editions=copy.deepcopy(base_originals)
        apply_base_corrections(base_editions,base_originals,base_works,base_doc,idx["base_corpus_sha256"])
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
        hesiod_ids={'aau-aa','aau-ab','aau-ac','aau-ad','aau-ae','aau-af','aau-ag'}
        for w in catalog["works"]:
            wid=w["id"]; aid=w["author"]; title=w.get("title",""); genre=w.get("genre","")
            edition_name="editions/"+w["bundle"]+".json"
            ed=base_editions.get(edition_name) or json.loads(z.read(edition_name))
            sections=ed["sections"]
            source=[s for s in sections if str(s.get("grc","")).strip()]
            greek=ed.get("directGreek",{}).get("sections",{})
            en={str(s.get("ref","")):s for s in ed.get("views",{}).get("en",[])}
            new_english=english_overlays.get(wid,{})
            en.update(new_english)
            added=delta.get(wid,set())
            elc=enc=eld=end=0
            for s in source:
                ref=str(s["ref"]); blocks=greek.get(ref,[])
                if wid in prior_ids and ref not in added and not (isinstance(blocks,list) and any(str(b.get("text","")).strip() for b in blocks)):
                    raw = s["grc"]
                    stripped = re.sub(r"\[(?:ln_|spk_|para|Break in Text|Partial Letter|Idiosyncratic Papyrological Character)[^\]]*\]", "", raw)
                    tokens = greek_token_count(raw)
                    kind = ("NO_LETTERS_AFTER_MARKER_REMOVAL" if not any(c.isalpha() for c in stripped)
                            else "NON_GREEK_TEXT_REVIEW" if not tokens else "GREEK_BEARING_REQUIRES_MANUAL_REVIEW")
                    remaining_short_gaps.append({"work_id":wid,"bundle":w["bundle"],"title":title,
                        "ref":ref,"label":s.get("label",""),"grc":raw,
                        "source_grc_sha256":hashlib.sha256(raw.encode("utf-8")).hexdigest(),
                        "greek_source_tokens":tokens,"source_characters":len(raw),"triage":kind})
                if ref in added:
                    elc+=1; eld+=1
                elif isinstance(blocks,list) and any(str(b.get("text","")).strip() for b in blocks):
                    elc+=1; eld+=int(any(draft(b) for b in blocks))
                e=en.get(ref,s)
                if str(e.get("en","")).strip():
                    enc+=1; end+=int(draft(e))
            total=len(source)
            expected=w["translationCoverage"]
            if (total,elc,enc)!=(expected["el"]["total"],expected["el"]["translated"]+len(added),expected["en"]["translated"]+len(new_english)) or total!=expected["en"]["total"]:
                raise ValueError("Coverage differs from runtime catalogue: "+wid)
            portrait=covers.get("portraits",{}).get(aid,{}).get("file")
            kind="SPECIFIC" if wid in covers.get("specific",{}) else "THEMATIC" if wid in covers.get("themes",{}) else "GENRE" if genre in covers.get("genres",{}) else "SERIES_FALLBACK"
            theme=covers.get("specific",{}).get(wid,covers.get("themes",{}).get(wid,covers.get("genres",{}).get(genre,"lyceum")))
            scene=covers.get("scenes",{}).get(theme,{}).get("file") or "lyceum.jpg"
            if wid in extra_themes: kind="THEMATIC"; scene=extra_themes[wid]
            if wid=="hgw-bt": fragment_source={"work_id":wid,"bundle":w["bundle"],"sections":source}
            if wid in exact_source_ids and (elc or enc):
                editorial_sources[wid]={"work_id":wid,"bundle":w["bundle"],"sections":[{"ref":str(x["ref"]),"label":x.get("label",""),"grc":x["grc"],"source_grc_sha256":hashlib.sha256(x["grc"].encode("utf-8")).hexdigest()} for x in source]}
            # Separate full bilingual source evidence for the Aeschylus editorial cycle.
            # Keep the existing source-only exports and their schemas unchanged.
            if aid in {"emo", "buo", "izc", "kkk"}:
                editorial_sources["series-"+wid]={"work_id":wid,"bundle":w["bundle"],"title":title,"source_sections":total,"base_corpus_sha256":idx["base_corpus_sha256"],"sections":[{"ref":str(x["ref"]),"label":x.get("label",""),"grc":x["grc"],"source_grc_sha256":hashlib.sha256(x["grc"].encode("utf-8")).hexdigest(),"base_greek_blocks":greek.get(str(x["ref"]),[]),"english_view":en.get(str(x["ref"]),{}),"section_english":x.get("en",""),"has_greek_delta":str(x["ref"]) in added} for x in source]}
            # Export all Aristides work records, including covered ones, to reconcile
            # duplicate titles and source identity before translating larger works.
            if aid == "qwm":
                editorial_sources["aristides-"+wid]={"work_id":wid,"bundle":w["bundle"],"author_id":aid,"title":title,"source_sections":total,"el_covered":elc,"el_missing":total-elc,"en_covered":enc,"en_missing":total-enc,"base_corpus_sha256":idx["base_corpus_sha256"],"sections":[{"ref":str(x["ref"]),"label":x.get("label",""),"grc":x["grc"],"source_grc_sha256":hashlib.sha256(x["grc"].encode("utf-8")).hexdigest(),"base_greek_blocks":greek.get(str(x["ref"]),[]),"english_view":en.get(str(x["ref"]),{}),"section_english":x.get("en",""),"has_greek_delta":str(x["ref"]) in added} for x in source]}
            if wid in hesiod_ids:
                editorial_sources[wid]={"work_id":wid,"bundle":w["bundle"],"title":title,"source_sections":total,"base_corpus_sha256":idx["base_corpus_sha256"],"sections":[{"ref":str(x["ref"]),"label":x.get("label",""),"grc":x["grc"],"source_grc_sha256":hashlib.sha256(x["grc"].encode("utf-8")).hexdigest(),"base_greek_blocks":greek.get(str(x["ref"]),[]),"english_view":en.get(str(x["ref"]),{}),"section_english":x.get("en",""),"has_greek_delta":str(x["ref"]) in added} for x in source]}
            if wid in extra_baseline:
                assert total==extra_baseline[wid], "SHORT source count changed: "+wid
                extra_ranked.append({
                    "work_id":wid, "bundle":w["bundle"], "author_id":aid, "title":title,
                    "source_sections":total, "greek_source_tokens":sum(greek_token_count(x["grc"]) for x in source),
                    "source_characters":sum(len(x["grc"]) for x in source),
                    "el_covered":elc, "el_missing":total-elc,
                    "sections":[{"ref":str(x["ref"]),"label":x.get("label",""),"grc":x["grc"],
                        "source_grc_sha256":hashlib.sha256(x["grc"].encode("utf-8")).hexdigest()} for x in source],
                })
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
    assert sum(r["en_covered"] for r in rows)==proof["effective_counts"]["en"]
    rows.sort(key=lambda r:(r["author"].casefold(),r["title"].casefold(),r["work_id"]))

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
    assert sum(r["en_covered"] for r in ar)==idx["effective_counts"]["aristotle_en"]+sum(len(v) for k,v in english_overlays.items() if k.startswith("hgw-"))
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
    # SHORT draft reconciliation: read-only, never promotes draft counts to runtime.
    first_index=json.loads((ROOT/"data/library-audit/P220/0343e7dfd823/short-untranslated-index.json").read_text(encoding="utf-8"))
    first_ids={w["work_id"] for w in first_index["works"]}
    short_seen=set()
    short_report=[]
    short_reviewed=[]
    short_fingerprints={}
    current_rows={r["work_id"]:r for r in rows}
    with zipfile.ZipFile(corpus) as short_zip:
        for draft_path in sorted((ROOT/"data/translation-drafts").glob("SHORT-*-short-works-el.json")):
            pack=json.loads(draft_path.read_text(encoding="utf-8"))
            if pack.get("language")!="el":
                raise ValueError("Unexpected SHORT language: "+str(draft_path))
            for work in pack["works"]:
                wid=work["work_id"]
                if wid in short_seen:
                    raise ValueError("Duplicate SHORT work: "+wid)
                short_seen.add(wid)
                current=current_rows[wid]
                if work["bundle"]!=current["bundle"]:
                    raise ValueError("SHORT bundle mismatch: "+wid)
                edition=json.loads(short_zip.read("editions/"+current["bundle"]+".json"))
                actual={str(s["ref"]):s for s in edition["sections"] if str(s.get("grc","")).strip()}
                refs=set()
                for s in work["sections"]:
                    ref=str(s["ref"])
                    if ref in refs or ref not in actual:
                        raise ValueError("SHORT duplicate or missing ref: "+wid+"/"+ref)
                    refs.add(ref)
                    src=actual[ref]
                    if s["grc"]!=src["grc"] or s["label"]!=src.get("label","") or s["source_grc_sha256"]!=hashlib.sha256(src["grc"].encode("utf-8")).hexdigest():
                        raise ValueError("SHORT source mismatch: "+wid+"/"+ref)
                    rendering=s.get("modern_greek")
                    if (rendering is not None and (not isinstance(rendering,str) or not rendering.strip())) or not str(s.get("editorial_note","")).strip():
                        raise ValueError("SHORT invalid rendering or missing note: "+wid+"/"+ref)
                    if rendering is None and s.get("requires_philological_review") is not True:
                        raise ValueError("SHORT null rendering without review flag: "+wid+"/"+ref)
                if refs!=set(actual):
                    raise ValueError("SHORT incomplete ref inventory: "+wid)
                fingerprint=hashlib.sha256("\\n".join(actual[ref]["grc"] for ref in actual).encode("utf-8")).hexdigest()
                short_fingerprints.setdefault(fingerprint,[]).append(wid)
                status=work.get("review_status","ADDITIONAL_PHILOLOGICAL_REVIEW_REQUIRED")
                existing=set(edition.get("directGreek",{}).get("sections",{}))|delta.get(wid,set())
                internally_reviewed=status=="INTERNAL_PHILOLOGICAL_REVIEW_COMPLETE_NOT_RUNTIME_APPLIED" and all(s.get("requires_philological_review") is False for s in work["sections"])
                nonempty_renderings=sum(isinstance(s.get("modern_greek"),str) and bool(s["modern_greek"].strip()) for s in work["sections"])
                partial_or_summary=status in {"PARTIAL_TRANSLATION_NOT_RUNTIME_ELIGIBLE","HISTORICAL_SUMMARY_ONLY","FRAGMENTARY_TRACE_ONLY"}
                entry={"work_id":wid,"bundle":work["bundle"],"draft_file":str(draft_path.relative_to(ROOT)),"sections":len(refs),"status":status,"nonempty_renderings":nonempty_renderings,"unrendered_sections":len(refs)-nonempty_renderings,"partial_or_summary":partial_or_summary,"existing_translation_refs":sorted(refs&existing),"source_fingerprint":fingerprint,"internally_reviewed":internally_reviewed}
                short_report.append(entry)
                if internally_reviewed and not refs&existing:
                    short_reviewed.append(entry)
    first_done=first_ids&short_seen
    second_index=json.loads((ROOT/"data/library-audit/P223/1b11d7b93cb7/short-next-untranslated-index.json").read_text(encoding="utf-8"))
    second_ids={w["work_id"] for w in second_index["works"]}
    if first_ids & second_ids:
        raise ValueError("SHORT cohort overlap")
    short_by_id={x["work_id"]:x for x in short_report}
    def cohort_stats(ids):
        records=[short_by_id[wid] for wid in sorted(ids & short_seen)]
        return {"total":len(ids),"processed":len(records),"missing":sorted(ids-short_seen),"internally_reviewed":sum(x["internally_reviewed"] for x in records),"runtime_covered":sum(len(x["existing_translation_refs"])==x["sections"] for x in records),"sections":sum(x["sections"] for x in records),"status_counts":dict(Counter(x["status"] for x in records))}
    third_index=json.loads((ROOT/"data/library-audit/P298/cd9b816b0acd/short-next-untranslated-index.json").read_text(encoding="utf-8"))
    third_ids={w["work_id"] for w in third_index["works"]}
    if len(third_ids)!=100 or third_ids & (first_ids|second_ids):
        raise ValueError("Invalid third SHORT cohort")
    third_stats=cohort_stats(third_ids)
    third_stats["partial_or_summary_records"]=sum(short_by_id[wid]["partial_or_summary"] for wid in third_ids & short_seen)
    third_stats["unrendered_sections"]=sum(short_by_id[wid]["unrendered_sections"] for wid in third_ids & short_seen)
    write_json(args.output/"short-cohort-progress.json",{"status":"STRUCTURAL_AUDIT_NOT_INDEPENDENT_PHILOLOGICAL_CERTIFICATION","first":cohort_stats(first_ids),"second":cohort_stats(second_ids),"third":third_stats,"combined":cohort_stats(first_ids|second_ids|third_ids),"subsequent_processed":len(short_seen-(first_ids|second_ids|third_ids))})
    write_json(args.output/"short-draft-audit.json",{"status":"SOURCE_ALIGNMENT_VERIFIED_NOT_RUNTIME_CERTIFICATION","first_group_total":len(first_ids),"first_group_processed":len(first_done),"first_group_missing":sorted(first_ids-short_seen),"draft_records":len(short_report),"draft_sections":sum(x["sections"] for x in short_report),"internally_reviewed_records":sum(x["internally_reviewed"] for x in short_report),"status_counts":dict(Counter(x["status"] for x in short_report)),"exact_parallel_groups":[v for v in short_fingerprints.values() if len(v)>1],"records":short_report})
    write_json(args.output/"short-reviewed-integration-candidates.json",{"status":"CANDIDATES_ONLY_NOT_APPLIED","records":short_reviewed,"note":"Source alignment and absence of an existing translation are structural checks, not independent philological certification."})
    next_index=[]
    for rank,candidate in enumerate((x for x in short_candidates if x["work_id"] not in short_seen and x["work_id"] not in first_ids and x["work_id"] not in second_ids and x["work_id"] not in third_ids),1):
        if rank>100: break
        filename=f"short-next-{candidate['work_id']}-source.json"
        write_json(args.output/filename,candidate)
        next_index.append({**{k:v for k,v in candidate.items() if k!="sections"},"rank":rank,"file":filename})
    write_json(args.output/"short-next-untranslated-index.json",{"status":"SOURCE_ONLY_NOT_TRANSLATED","excluded_processed_records":len(short_seen),"exported_works":len(next_index),"ranking":"estimated Greek word count, section count, work ID","works":next_index})
    summary["short_drafts"]={"first_group_total":len(first_ids),"first_group_processed":len(first_done),"draft_records":len(short_report),"draft_sections":sum(x["sections"] for x in short_report),"reviewed_integration_candidates":len(short_reviewed),"next_group_exported":len(next_index)}
    translated=[r for r in rows if r["el_covered"] or r["en_covered"]]
    # Route verified later material to its own series; keep the rest explicitly
    # provisional rather than mistaking absence from the list for ancient authorship.
    scope=json.loads((ROOT/"data/catalogue-scope/ancient-only-exclusions.json").read_text(encoding="utf-8"))
    historical=historical_series_inventory(rows,scope)
    by_author={g["author_id"]:g for g in historical}
    known=[g for g in historical if g["status"]=="VERIFIED_LATER"]
    verified_ancient=[g for g in historical if g["status"]=="VERIFIED_ANCIENT_AUTHOR"]
    ancient_ids={wid for g in verified_ancient for wid in g["verified_ancient_work_ids"]}
    pending=[g for g in historical if g["status"]=="HISTORICAL_REVIEW_REQUIRED"]
    series_summary={
        "status":"PARTIAL_HISTORICAL_CLASSIFICATION",
        "catalogue_works":len(rows),"catalogue_identities":len(historical),
        "verified_later_identities":len(known),"verified_later_works":sum(len(g["work_ids"]) for g in known),
        "verified_ancient_identities":len(verified_ancient),"works_attributed_to_verified_ancient_authors":sum(len(g["work_ids"]) for g in verified_ancient),
        "verified_ancient_works":len(ancient_ids),
        "pending_identities":len(pending),"pending_works":sum(len(g["work_ids"]) for g in pending)+sum(len(g["work_ids"])-len(g["verified_ancient_work_ids"]) for g in verified_ancient),
        "verified_later_missing_synopses":sum(g["missing_synopses"] for g in known),
        "pending_missing_synopses":sum(w["backcover_paragraphs"]!=2 and w["work_id"] not in ancient_ids and by_author[w["author_id"]]["status"]!="VERIFIED_LATER" for w in rows)}
    assert series_summary["verified_later_works"]+series_summary["verified_ancient_works"]+series_summary["pending_works"]==len(rows)
    write_json(args.output/"historical-series-inventory.json",{**series_summary,"authors":historical})
    summary["historical_series"]=series_summary
    groups=synopsis_author_groups(rows)
    queue=[w for _,_,missing in groups for w in missing]
    assert len(queue)==sum(r["backcover_paragraphs"]!=2 for r in rows)
    assert len({w["work_id"] for w in queue})==len(queue)
    # Legacy queue files remain complete inventories, not a permission to draft.
    # Process each author as one unit and preserve all verified existing synopses.
    groups.sort(key=lambda g:by_author[g[0]]["status"]!="VERIFIED_LATER")
    batches=list(synopsis_shards(groups))
    keys=("work_id","author_id","author","title","genre","bundle","source_sections","el_covered","en_covered","portrait_asset","illustration_kind","illustration_asset")
    def editorial_row(w):
        status=by_author[w["author_id"]]
        verified=status["status"]=="VERIFIED_LATER" or w["work_id"] in ancient_ids
        return {**{k:w[k] for k in keys},"historical_status":status["status"] if status["status"]=="VERIFIED_LATER" else "VERIFIED_ANCIENT_WORK" if verified else "HISTORICAL_REVIEW_REQUIRED",
                "editorial_series":status["series"] if verified else None,"historical_period":status["period"],
                "eligible_for_synopsis":verified and bool(w["source_sections"])}
    for number,batch in enumerate(batches,1):
        write_json(args.output/f"editorial-queue-{number:03}.json",[editorial_row(w) for w in batch])
    for path in args.output.glob("editorial-queue-*.json"):
        match=re.fullmatch(r"editorial-queue-(\\d+)\\.json",path.name)
        if match and int(match.group(1))>len(batches):
            path.unlink()
    author_queue=[{
        "author_id":aid,"author":works[0]["author"],"catalogue_works":len(works),
        "existing_two_paragraphs":len(works)-len(missing),"missing_synopses":len(missing),
        "historical_status":by_author[aid]["status"],"editorial_series":by_author[aid]["series"],
        "status":"HISTORICAL_REVIEW_REQUIRED" if any(not (by_author[aid]["status"]=="VERIFIED_LATER" or w["work_id"] in ancient_ids) for w in missing)
                 else "SOURCE_REVIEW_REQUIRED" if any(not w["source_sections"] for w in missing) else "EDITORIAL_PENDING",
        "works":[editorial_row(w) for w in missing]
    } for aid,works,missing in groups]
    write_json(args.output/"editorial-author-queue.json",{
        "status":"INVENTORY_ONLY_NOT_EDITORIAL_APPROVAL",
        "catalogue_works":len(rows),"remaining_authors":len(groups),"missing_synopses":len(queue),
        "ordering":"verified series first; source availability, missing works per author, normalized name, stable ID",
        "authors":author_queue})
    assert len(extra_ranked)==483 and len({w["work_id"] for w in extra_ranked})==483
    extra_ranked.sort(key=lambda w:(w["greek_source_tokens"]==0,w["greek_source_tokens"],w["source_characters"],w["source_sections"],w["work_id"]))
    extra_index = []
    for rank, candidate in enumerate(extra_ranked, 1):
        row = {k:v for k,v in candidate.items() if k!="sections"}
        row["rank"] = rank
        row["status"] = ("NO_GREEK_TOKENS_REQUIRES_SOURCE_REVIEW" if not row["greek_source_tokens"]
                         else "SOURCE_ONLY_NOT_TRANSLATED" if not row["el_covered"] else "CURRENT_COVERAGE_CHANGED")
        # Export every still-incomplete fixed-cohort source, including Latin/marker-only records.
        # Source export alone must not change coverage or certify translation.
        if row["el_missing"]:
            filename = "short-extra-"+candidate["work_id"]+"-source.json"
            write_json(args.output/filename,candidate)
            row["file"] = filename
        extra_index.append(row)
    write_json(args.output/"short-extra-ranked-index.json", {
        "status":"CANONICAL_SOURCE_TOKEN_RANKING_NOT_PHILOLOGICAL_CERTIFICATION",
        "baseline_pass":569,"audit_pass":proof["pass"],"records":483,"source_sections":2474,
        "ranking":"Greek-containing source tokens (zero last), characters, section count, work ID",
        "metric_note":"Layout markers excluded; restorations retained; split words/fragments may differ from linguistic counts.",
        "works":extra_index})
    summary["short_extra_rank"]={"baseline_pass":569,"records":483,"source_sections":2474,
        "nonzero_greek_token_records":sum(w["greek_source_tokens"]>0 for w in extra_ranked),
        "exported_sources":sum("file" in w for w in extra_index)}
    remaining_short_gaps.sort(key=lambda x:(x["work_id"],x["ref"]))
    gap_keys = {(w["work_id"],w["ref"]) for w in remaining_short_gaps}
    assert len(gap_keys)==len(remaining_short_gaps), "Duplicate historical SHORT gaps"
    assert len(remaining_short_gaps)==sum(w["el_missing"] for w in rows if w["work_id"] in prior_ids), "Residual SHORT reconciliation failed"
    gap_summary = {"works":len({w["work_id"] for w in remaining_short_gaps}),
        "records":len(remaining_short_gaps),"triage_counts":dict(Counter(w["triage"] for w in remaining_short_gaps))}
    write_json(args.output/"short-historical-residual-gaps.json", {
        "status":"SOURCE_TRIAGE_ONLY_NOT_COVERAGE_OR_PHILOLOGICAL_CERTIFICATION",
        "audit_pass":proof["pass"],"historical_cohort":len(prior_ids),**gap_summary,
        "metric_note":"Greek-bearing text may be illegible; Latin text may contain substantive testimonia. No category is automatically translated or certified.",
        "entries":remaining_short_gaps})
    summary["short_historical_residual_gaps"]=gap_summary
    summary["editorial_queue"]={"remaining":len(queue),"remaining_authors":len(groups),"shard_size":50,"target_shard_size":50,"shards":len(batches),"author_groups_indivisible":True,"verified_later_missing":series_summary["verified_later_missing_synopses"],"historical_review_pending":series_summary["pending_missing_synopses"]}
    summary["translated_works"]=aggregate(translated)
    write_json(args.output/"summary.json",summary)
    print(json.dumps(summary,ensure_ascii=False))
if __name__=="__main__": main()
