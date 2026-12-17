#!/usr/bin/env python3
"""Read-only inventory of Herodotus canonical sections and chapter drafts.
Never merge chapter-level translations into paragraph-level runtime records.
"""
import hashlib
import json
import re
import zipfile
from collections import Counter, defaultdict
from pathlib import Path
from apply_translation_deltas import ROOT, BASE_NAME, stage, require

WORK = "elu-aa"
def load(path):
    return json.loads(path.read_text(encoding="utf-8"))

def chapter_key(ref):
    s = str(ref).strip()
    if s.lower() in {"1.pr","1.proem","1.0","1.0.1","1.1.0","pr","proem"}:
        return "1.pr"
    match = re.fullmatch(r"([1-9])\.(\d+)([A-Za-z]?)(?:\.\d+)*", s)
    if match:
        return f"{match[1]}.{int(match[2])}{match[3].upper()}"
    return None

def audit_section_candidates(source, translated):
    """Compare staged section translations with the exact pinned Greek records.
    Never mutate the corpus or the translation index.
    """
    results = []
    seen = set()
    candidate_root = ROOT/"data/herodotus-editorial-reviews"
    candidate_paths = list(candidate_root.glob("HER-*-*-sections-*-el.json"))
    for path in sorted(candidate_paths):
        d = load(path)
        require(d.get("format") == "HELLENIKA Herodotus section candidate v1", "Unexpected candidate format: "+path.name)
        require(d.get("work_id") == WORK and d.get("language") == "el", "Wrong candidate work/language")
        rows = d["entries"]
        require(d.get("entry_count") == len(rows), "Candidate count mismatch: "+path.name)
        records = []
        for e in rows:
            ref = str(e["ref"])
            require(ref not in seen, "Duplicate staged candidate: "+ref)
            seen.add(ref)
            rendering = str(e.get("rendering_status", "")).upper()
            if any(word in rendering for word in ("ABRIDGED", "SUMMARY", "PARTIAL")):
                records.append({"ref": ref, "status": "ABRIDGED_NOT_ADMISSIBLE"})
                continue
            require(isinstance(e.get("source_grc"), str) and e["source_grc"].strip()
                    and isinstance(e.get("modern_greek"), str) and e["modern_greek"].strip(),
                    "Missing source or translation: " + ref)
            row = source.get(ref)
            if row is None:
                records.append({"ref":ref,"status":"UNKNOWN_CANONICAL_REF"})
                continue
            grc = row["grc"]
            exact = e["source_grc"] == grc
            whitespace_match = " ".join(e["source_grc"].split()) == " ".join(grc.split())
            status = ("ALREADY_INDEXED" if ref in translated else
                      "EXACT_SOURCE_MATCH" if exact else
                      "WHITESPACE_ONLY_MATCH" if whitespace_match else "SOURCE_DIFFERENCE_REVIEW_REQUIRED")
            rec = {"ref":ref,"status":status,"label":row.get("label"),
                   "grc_characters":len(grc),"source_grc_sha256":hashlib.sha256(grc.encode("utf-8")).hexdigest()}
            if not exact and not whitespace_match:
                rec["canonical_grc"] = grc
            records.append(rec)
        results.append({"file":str(path.relative_to(ROOT)).replace("\\","/"),"count":len(records),
                        "statuses":dict(Counter(r["status"] for r in records)),"records":records})
    return results

def main():
    idx = load(ROOT/"data/translation-deltas/index.json")
    corpus = ROOT / BASE_NAME
    proof = stage(corpus, None, idx, verify_only=True)
    with zipfile.ZipFile(corpus) as z:
        cat = json.loads(z.read("catalog.json"))
        w = next(w for w in cat["works"] if w["id"] == WORK)
        name = "editions/" + w["bundle"] + ".json"
        ed = json.loads(z.read(name))
    rows = ed["sections"]
    source = {str(s["ref"]):s for s in rows}
    require(len(source)==len(rows), "Duplicate canonical ref")
    base = set(ed.get("directGreek",{}).get("sections",{}))
    indexed = [str(r) for d in idx["deltas"] if d["work_id"] == WORK for r in d["refs"]]
    require(len(indexed)==len(set(indexed)) and not base.intersection(indexed), "Duplicate runtime translation")
    require((base|set(indexed))<=set(source), "Unknown translated refs")
    groups=defaultdict(list)
    unknown=[]
    for ref, row in source.items():
        key=chapter_key(ref)
        if key is None:
            unknown.append({"ref":ref,"label":row.get("label")})
            continue
        grc=row["grc"]
        require(grc.strip(),"Empty source: "+ref)
        groups[key].append({"ref":ref,"label":row.get("label"),"grc_characters":len(grc),"source_grc_sha256":hashlib.sha256(grc.encode("utf-8")).hexdigest(),"translated":ref in base or ref in indexed})
    drafts=defaultdict(list)
    files=[]
    for path in sorted((ROOT/"data/herodotus-edition-drafts").glob("*.json")):
        d=load(path)
        if d.get("language")!="el" or not isinstance(d.get("entries"),list):
            continue
        entries=d["entries"]
        seen=set()
        for e in entries:
            ref=str(e["ref"])
            require(ref not in seen and str(e.get("el","")).strip(), f"Duplicate/empty draft {path.name}: {ref}")
            seen.add(ref)
            drafts[ref].append(path.name)
        files.append({"file":path.name,"entries":len(entries),"sha256":hashlib.sha256(path.read_bytes()).hexdigest()})
    duplicates={ref:files for ref,files in drafts.items() if len(files)>1}
    # A numerical chapter draft can cover several lettered canonical groups.
    # Preserve the exact canonical refs and flag any shared draft for segmentation.
    base_group = lambda key: re.sub(r"[A-Z]$", "", key)
    known_keys = set(groups) | {base_group(k) for k in groups}
    unmapped=sorted(set(drafts)-known_keys)
    mapping=[]
    for key, records in groups.items():
        parent=base_group(key)
        matched=sorted(set(drafts.get(key,[])+([] if parent==key else drafts.get(parent,[]))))
        mapping.append({"chapter":key,"canonical_sections":records,"draft_files":matched,"requires_segmentation":bool(matched) and (len(records)>1 or (parent!=key and parent in drafts))})
    by_book={}
    for book in range(1,10):
        group=[r for k,v in groups.items() if k.startswith(f"{book}.") for r in v]
        by_book[str(book)]={"canonical_sections":len(group),"indexed_sections":sum(r["translated"] for r in group),"chapter_groups":sum(k.startswith(f"{book}.") for k in groups),"draft_chapters":sum(k.startswith(f"{book}.") for k in drafts)}
    report={"status":"READ_ONLY_MAPPING_NOT_TRANSLATION_CERTIFICATION","work_id":WORK,"edition_file":name,"source_corpus_sha256":idx["base_corpus_sha256"],"materializer_proof":proof,"canonical_total":len(rows),"base_translated":len(base),"delta_translated":len(indexed),"by_book":by_book,"draft_files":files,"draft_unique_refs":len(drafts),"duplicate_draft_refs":duplicates,"unmapped_draft_refs":unmapped,"unknown_canonical_refs":unknown,"mapping":mapping}
    report["book_I_open_source_records"] = [dict(ref=ref, label=row.get("label"), grc=row["grc"], grc_characters=len(row["grc"]), source_grc_sha256=hashlib.sha256(row["grc"].encode("utf-8")).hexdigest()) for ref, row in source.items() if ref.startswith("1.") and ref not in base and ref not in indexed]
    report["section_candidate_audits"] = audit_section_candidates(source, base | set(indexed))
    report["candidate_status_totals"] = dict(Counter(r["status"] for group in report["section_candidate_audits"] for r in group["records"]))
    Path("P268-herodotus-canonical-audit.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k!="mapping"},ensure_ascii=False,indent=2))
if __name__=="__main__":
    main()
