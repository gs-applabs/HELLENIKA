"""Recover reviewed historical text against the immutable corpus, without activating unchecked drafts."""
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

def digest(text):
    return hashlib.sha256(text.encode("utf-8")).hexdigest()

def reconcile(archive, catalog, base_hash, output, delta_index, english_overlays):
    works = {w["id"]: w for w in catalog["works"]}
    reports = ROOT / "data/english-edition-reviews"
    consolidated = reports / "EN033-consolidated-thucydides-book-III.json"
    proof = read(ROOT / "data/thucydides-audit/EN033-book-III-source-hash-comparison.json")
    third = read(consolidated)
    unresolved = set(third["open_refs"]) | {e["ref"] for e in proof["entries"] if not e["matching_modes"]}
    reviewed = {}
    conflicts = set()
    for path in sorted(reports.glob("EN*-thucydides-books-I-II.json")) + [consolidated]:
        for entry in read(path)["entries"]:
            ref = str(entry["ref"])
            if entry.get("requires_english_philological_review") is not False or entry.get("publication_ready") is not False or not entry.get("english","").strip():
                unresolved.add(ref)
                continue
            if ref in reviewed and (reviewed[ref][0]["english"], reviewed[ref][0]["source_grc_sha256"]) != (entry["english"], entry["source_grc_sha256"]):
                conflicts.add(ref)
            reviewed[ref] = (entry, str(path.relative_to(ROOT)))
    edition = read_edition(archive, works["dny-aa"])
    source = {str(s["ref"]):s for s in edition["sections"]}
    views = {str(v["ref"]):v for v in edition.get("views",{}).get("en",[])}
    active = {}
    for path in sorted((ROOT/"data/editorial-corrections").glob("*-base.json")):
        for entry in read(path)["entries"]:
            if entry["work_id"] == "dny-aa":
                active[str(entry["ref"])] = entry
    rows, skipped, already = [], [], []
    for ref, (entry, path) in reviewed.items():
        s = source.get(ref)
        reason = None
        if ref in unresolved or ref in conflicts:
            reason = "open_or_conflicting_review"
        elif not s or digest(s["grc"]) != entry["source_grc_sha256"]:
            reason = "runtime_source_mismatch"
        elif ref in english_overlays.get("dny-aa",{}):
            reason = "existing_active_english_overlay"
        elif ref in active:
            if active[ref].get("english",{}).get("revised") == entry["english"]:
                already.append(ref)
                continue
            reason = "existing_base_correction_overlap"
        else:
            old = (views[ref] if ref in views else s).get("en","")
            if not old.strip():
                reason = "not_an_existing_english_translation"
            elif old == entry["english"]:
                already.append(ref)
                continue
            else:
                rows.append({"work_id":"dny-aa","ref":ref,"label":s["label"],
                             "source_grc_sha256":entry["source_grc_sha256"],
                             "editorial_note":"Recovered direct Greek review; " + path + "; " + entry.get("note",""),
                             "english":{"origin":"view" if ref in views else "section","original":old,"revised":entry["english"]}})
        if reason:
            skipped.append({"ref":ref,"reason":reason,"source_review":path})
    for ref in sorted(unresolved-set(reviewed)):
        skipped.append({"ref":ref,"reason":"open_review_not_eligible"})
    # Outputs are standard base-correction documents, not activated until independently
    # checked by the existing production loader and explicitly copied into the active directory.
    packs=[]
    for i in range(0,len(rows),50):
        name=f"recovery-thucydides-en-{i//50+1:03d}-base.json"
        doc={"format":"HELLENIKA base editorial correction v1","status":"AI_REVIEWED_DRAFT",
             "base_corpus_sha256":base_hash,"source_review":"data/english-edition-reviews/",
             "entries":rows[i:i+50]}
        (output/name).write_text(json.dumps(doc,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        packs.append({"file":name,"entries":len(doc["entries"])})
    # Recover exact missing English anchors for Herodotus, not chapter-wide duplicates.
    w=works["elu-aa"]
    ed=read_edition(archive,w)
    en={str(v["ref"]):v for v in ed.get("views",{}).get("en",[])}
    en.update(english_overlays.get("elu-aa",{}))
    missing=[{"ref":str(s["ref"]),"label":s["label"],"grc":s["grc"],"source_grc_sha256":digest(s["grc"])}
             for s in ed["sections"] if not (en.get(str(s["ref"]),s).get("en") or "").strip()]
    (output/"recovery-herodotus-missing-en-source.json").write_text(json.dumps(
        {"work_id":"elu-aa","bundle":w["bundle"],"base_corpus_sha256":base_hash,"source_sections":len(ed["sections"]),
         "expected_base_en":w["translationCoverage"]["en"]["translated"],"sections":missing},ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    # Account for historical Greek section drafts against the actual canonical refs,
    # distinguishing chapter-level drafts from section-level packages.
    indexed={}
    for item in delta_index["deltas"]:
        indexed.setdefault(item["work_id"],set()).update(str(r) for r in item["refs"])
    history=[]
    edition_cache={}
    for folder in ("translation-drafts","translation-reviews","herodotus-edition-drafts"):
        for path in sorted((ROOT/"data"/folder).glob("*.json")):
            doc=read(path)
            if folder=="herodotus-edition-drafts":
                history.append({"file":str(path.relative_to(ROOT)),"kind":"chapter_level_requires_alignment",
                                "entries":len(doc.get("entries",[]))})
                continue
            groups=doc.get("works")
            if not isinstance(groups,list):
                groups=[doc]
            found=0
            remaining=[]
            for g in groups:
                if not isinstance(g,dict):
                    continue
                wid=g.get("work_id") or doc.get("work_id")
                if wid not in works:
                    continue
                entries=g.get("sections",g.get("entries",[]))
                if not isinstance(entries,list):
                    continue
                for e in entries:
                    if not isinstance(e,dict) or not isinstance(e.get("modern_greek"),str) or not e["modern_greek"].strip() or "ref" not in e:
                        continue
                    ref=str(e["ref"])
                    if ref in indexed.get(wid,set()):
                        found+=1
                        continue
                    if wid not in edition_cache:
                        base=read_edition(archive,works[wid])
                        edition_cache[wid]=({str(s["ref"]):s for s in base["sections"]},base.get("directGreek",{}).get("sections",{}))
                    src, gr=edition_cache[wid]
                    if any(str(b.get("text","")).strip() for b in gr.get(ref,[])):
                        found+=1
                    else:
                        s=src.get(ref)
                        reason=("source_hash_matches_missing" if s and e.get("source_grc_sha256")==digest(s["grc"])
                                else "requires_source_alignment_or_hash")
                        remaining.append({"work_id":wid,"ref":ref,"reason":reason})
            history.append({"file":str(path.relative_to(ROOT)),"kind":"section_draft_or_review",
                            "covered_records":found,"unresolved":remaining})
    report={"format":"HELLENIKA cross-session reconciliation v1","base_corpus_sha256":base_hash,
            "status":"SOURCE_BOUND_RECOVERY_CANDIDATES_NOT_ACTIVE",
            "thucydides":{"reviewed_refs":len(reviewed),"eligible_corrections":len(rows),"already_active_or_same":already,
                          "excluded":skipped,"packs":packs},
            "herodotus_missing_en":len(missing),"historical_greek_files":history,
            "scope":"Canonical coverage and exact source bindings only; no independent editorial or runtime certification."}
    (output/"cross-session-reconciliation.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")

def read_edition(archive, work):
    return json.loads(archive.read("editions/"+work["bundle"]+".json"))
