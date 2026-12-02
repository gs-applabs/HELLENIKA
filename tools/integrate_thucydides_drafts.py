#!/usr/bin/env python3
"""Bind P193-P220 complete drafts to the immutable canonical corpus.

Run only in a clean, disposable checkout. A canonical ref/hash match does not
constitute philological review. Partial passages remain excluded from coverage.
"""
import argparse
import copy
import hashlib
import json
from pathlib import Path
import zipfile

from apply_translation_deltas import ROOT, BASE_NAME, stage, encode, require

INDEX = ROOT / "data/translation-deltas/index.json"
CP = ROOT / "data/translation-checkpoint.json"
REPORT = ROOT / "data/thucydides-audit/P221-canonical.json"
WORK = "dny-aa"
ED = "editions/tlg0003.tlg001.json"
GROUPS = (("IV",193,198),("V",199,203),("VI",204,209),("VII",210,214),("VIII",215,220))
PARTIAL = "ABRIDGED_DRAFT_REQUIRES_FULL_EDITORIAL_REVIEW"

def load(path):
    return json.loads(path.read_bytes())

def write(path, obj):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(encode(obj))

def git_blob(raw):
    return hashlib.sha1(b"blob "+str(len(raw)).encode()+b"\0"+raw).hexdigest()

def sortrefs(refs):
    return sorted(refs,key=lambda r:tuple(map(int,r.split("."))))

def collect(index, source, base):
    indexed = [r for d in index["deltas"] if d["work_id"] == WORK for r in d["refs"]]
    require(len(indexed)==len(set(indexed)) and not set(indexed)&base,"Invalid prior coverage")
    covered = set(indexed)|base
    require(covered<=source.keys(),"Unknown prior references")
    gaps = set(source)-covered
    pin = load(ROOT/"data/translation-deltas/P192.json")["source_pin"]
    drafts, observed, partials = [], set(), set()
    for roman,a,z in GROUPS:
        for p in range(a,z+1):
            path = ROOT/f"data/translation-drafts/P{p}-thucydides-book-{roman}.json"
            raw = path.read_bytes()
            obj = json.loads(raw)
            require(obj["proposed_pass"]==p and obj["base_pass"]==index["base_pass"],"Draft pass/base mismatch")
            require(obj["work_id"]==WORK and obj["edition_file"]==ED and obj["language"]=="el","Draft identity mismatch")
            require(obj["source_pin_expected"]==pin,"Source pin mismatch")
            rows = obj["entries"]
            require(len(rows)==obj["new_el"] and rows[0]["ref"]==obj["first_ref"] and rows[-1]["ref"]==obj["last_ref"],"Draft count/endpoints")
            full = []
            for row in rows:
                ref = row["ref"]
                require(ref not in observed,"Duplicate staged ref "+ref)
                observed.add(ref)
                require(row["modern_greek"].strip() and row["requires_philological_review"] is True,"Invalid text "+ref)
                status = row.get("editorial_status")
                require(status in (None,PARTIAL),"Unknown editorial status "+ref)
                if status==PARTIAL:
                    partials.add(ref)
                else:
                    require("Μερική απόδοση" not in row["modern_greek"],"Unflagged partial "+ref)
                    full.append(row)
            require(len(full)==obj.get("full_draft_entries",len(rows)),"Full count mismatch "+str(p))
            drafts.append((p,git_blob(raw),full))
    report = {
        "work_id":WORK,"edition_file":ED,"canonical_total":len(source),"indexed_before":len(covered),
        "staged_unique":len(observed),"full_drafts":len(observed-partials),
        "partial_refs":sortrefs(partials),"missing_from_drafts":sortrefs(gaps-observed),
        "staged_not_in_canonical_gaps":sortrefs(observed-gaps),
        "base_corpus_sha256":index["base_corpus_sha256"],"source_pin":pin,
        "draft_blobs":[{"pass":p,"git_blob":sha,"full":len(rows)} for p,sha,rows in drafts],
        "status":"REFERENCE_MATCH" if observed==gaps else "REFERENCE_MISMATCH_BLOCKED",
        "philological_status":"REVIEW_PENDING; ref/hash alignment is not translation fidelity"
    }
    write(REPORT,report)
    require(observed==gaps,"Canonical gaps differ from staged refs; see report")
    require((len(source),len(observed),len(partials))==(3587,2074,20),"Unexpected audited counts")
    return drafts,report

def apply(index, cp, source, drafts, report, corpus):
    before = copy.deepcopy(index["effective_counts"])
    batch = index["active_batch"]
    added = 0
    for p,draft_blob,rows in drafts:
        require(p==index["deltas"][-1]["pass"]+1 and rows,"Invalid new pass")
        entries = []
        for row in rows:
            ref = row["ref"]
            s = source[ref]
            grc = s["grc"]
            require(grc.strip() and s["label"]==row["label"],"Canonical label mismatch "+ref)
            entries.append({"ref":ref,"label":s["label"],"source_grc_sha256":hashlib.sha256(grc.encode("utf-8")).hexdigest(),
                            "grc_characters":len(grc),"modern_greek":row["modern_greek"],"requires_philological_review":True})
            batch["completed"]+=1
            batch["remaining_target"]=batch["target"]-batch["completed"]
            if not batch["remaining_target"]:
                index["completed_batches"].append({**batch,"completed_at_pass":p,"completion_ref":ref,"work_id":WORK})
                batch={"number":batch["number"]+1,"target":batch["target"],"completed":0,"remaining_target":batch["target"]}
        delta={"format":"HELLENIKA translation delta v1","pass":p,"base_pass":index["base_pass"],
            "base_master_sha256":index["base_master_sha256"],"base_commit":index["base_commit"],
            "work_id":WORK,"edition_file":ED,"source_corpus_sha256":index["base_corpus_sha256"],
            "source_pin":report["source_pin"],"language":"el","status":"TRANSLATED_DRAFT_UNREVIEWED",
            "staged_draft_blob":draft_blob,"source_alignment":"CANONICAL_REF_LABEL_HASH_BOUND; SEMANTIC_REVIEW_PENDING","entries":entries}
        rel=f"data/translation-deltas/P{p}.json"
        target=ROOT/rel
        require(not target.exists(),"Refusing to overwrite "+rel)
        raw=encode(delta)
        target.write_bytes(raw)
        index["deltas"].append({"path":rel,"git_blob":git_blob(raw),"work_id":WORK,"refs":[e["ref"] for e in entries],
            "new_el":len(entries),"words":sum(len(e["modern_greek"].split()) for e in entries),"pass":p})
        added+=len(entries)
    require(added==2054 and index["deltas"][-1]["pass"]==220,"Unexpected integration count")
    index["effective_counts"]["el"]+=added
    require(all(index["effective_counts"][k]==v for k,v in before.items() if k!="el"),"Unrelated coverage changed")
    index["active_batch"]=batch
    index["next_work"]=WORK
    index["next_ref"]=report["partial_refs"][0]
    index["continuation_note"]+=" P221: P193-P220 canonical draft integration, 2054 full drafts; 20 partial refs excluded. Semantic review and Windows verification pending."
    pending=cp["pending_translation_deltas"]
    pending["latest_pass"]=220
    pending["committed_sections_el"]=sum(d["new_el"] for d in index["deltas"])
    pending["committed_words_el"]=sum(d["words"] for d in index["deltas"])
    for key in ("effective_counts","active_batch","completed_batches","next_work","next_ref","status"):
        pending[key]=copy.deepcopy(index[key])
    pending["note"]+=" P221 canonical draft integration, 2054 full drafts, 20 partial refs excluded; final philological and Windows review pending."
    pending["runtime_integration"].update({"latest_pass":220,"integrated_sections_el":pending["committed_sections_el"],
        "expected_counts":copy.deepcopy(index["effective_counts"]),"status":"INDEXED_FOR_AUTOMATIC_BUILD_P220_WINDOWS_TEST_PENDING"})
    proof=stage(corpus,None,index,verify_only=True)
    require(proof["pass"]==220,"Materializer pass mismatch")
    write(INDEX,index)
    write(CP,cp)
    report.update({"status":"CANONICAL_INDEX_VERIFIED_DRAFTS_ONLY","added":added,"indexed_pass_after":220,
                   "effective_counts":index["effective_counts"],"materializer_proof":proof,"windows":"NOT_RUN"})
    write(REPORT,report)

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply",action="store_true")
    args=parser.parse_args()
    idx=load(INDEX)
    corpus=ROOT/BASE_NAME
    require(stage(corpus,None,idx,verify_only=True)["pass"]==192,"Expected P192 index")
    with zipfile.ZipFile(corpus) as z:
        ed=json.loads(z.read(ED))
        cat=json.loads(z.read("catalog.json"))
        w=next(w for w in cat["works"] if w["id"]==WORK)
        src={str(s["ref"]):s for s in ed["sections"]}
        require("editions/"+w["bundle"]+".json"==ED and len(src)==len(ed["sections"])==w["translationCoverage"]["el"]["total"],"Canonical edition mismatch")
        base=set(ed.get("directGreek",{}).get("sections",{}))
        require(len(base)==w["translationCoverage"]["el"]["translated"],"Base coverage mismatch")
    drafts,report=collect(idx,src,base)
    if args.apply:
        apply(idx,load(CP),src,drafts,report,corpus)
    print(json.dumps(load(REPORT),ensure_ascii=False,indent=2))

if __name__=="__main__":
    main()
