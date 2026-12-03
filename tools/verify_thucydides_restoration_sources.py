#!/usr/bin/env python3
"""Read-only corpus/source verification for the remaining Thucydides gaps."""
import hashlib
import json
import unicodedata
import zipfile
from pathlib import Path
from apply_translation_deltas import ROOT, BASE_NAME, stage, require

def load(rel):
    return json.loads((ROOT / rel).read_text(encoding="utf-8"))

def norm(s):
    s = unicodedata.normalize("NFD", s.lower()).replace("\u0345", "ι")
    return "".join(c for c in s if c.isalpha()).replace("ς", "σ")

def main():
    index = load("data/translation-deltas/index.json")
    queue = load("data/thucydides-audit/P264-remaining-partials.json")
    draft = load("data/translation-drafts/P264-thucydides-book-VII-restorations.json")
    corpus = ROOT / BASE_NAME
    proof = stage(corpus, None, index, verify_only=True)
    require(index["base_corpus_sha256"] == draft["source_corpus_sha256"], "Wrong source corpus")
    with zipfile.ZipFile(corpus) as z:
        ed = json.loads(z.read(draft["edition_file"]))
    src = {str(s["ref"]):s for s in ed["sections"]}
    base = set(ed.get("directGreek",{}).get("sections",{}))
    indexed = [r for d in index["deltas"] if d["work_id"] == draft["work_id"] for r in d["refs"]]
    require(len(indexed)==len(set(indexed)) and not base.intersection(indexed), "Duplicate prior coverage")
    gaps = set(src)-base-set(indexed)
    require(gaps==set(queue["remaining_refs"]), "Remaining references changed; stop for reconciliation")
    require(len(src)==3587 and len(gaps)==19, "Unexpected coverage")
    candidates = {e["ref"]:e for e in draft["entries"]}
    require(len(candidates)==len(draft["entries"]) and candidates.keys()<=gaps, "Invalid candidate references")
    results = []
    for ref in queue["remaining_refs"]:
        s = src[ref]
        grc = s["grc"]
        require(grc.strip(), "Empty source: "+ref)
        c = candidates.get(ref)
        if c:
            require(s["label"]==c["label"] and c["modern_greek"].strip() and c["requires_philological_review"] is True, "Invalid draft: "+ref)
        results.append({"ref":ref,"label":s["label"],"source_grc_sha256":hashlib.sha256(grc.encode("utf-8")).hexdigest(),"grc_characters":len(grc),"public_edition_match":norm(grc)==norm(c["source_grc"]) if c else None})
    report = {"materializer":proof,"canonical_total":len(src),"indexed_total":len(src)-len(gaps),"remaining":results,"status":"SOURCE_PROOF_ONLY_NO_AUTOMATIC_PUBLICATION"}
    Path("P264-restoration-proof.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(report,ensure_ascii=False))
if __name__ == "__main__":
    main()
