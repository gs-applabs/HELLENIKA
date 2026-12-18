#!/usr/bin/env python3
"""Read-only retrospective triage of immutable and integrated GRC/EL/EN plus historical reviews.

A hit is a review candidate, never proof of corruption, a missing translation,
or independent philological certification. No automatic rewriting.
"""
import argparse
import collections
import hashlib
import json
import re
import tempfile
import zipfile
from pathlib import Path
from apply_translation_deltas import ROOT, BASE_NAME, stage

LAYOUT = re.compile(r"\[(?:ln_[^\]]*|spk_[^\]]*|para)\]", re.I)
MARKERS = {
    "replacement_character": re.compile("\ufffd"),
    "explicit_lacuna": re.compile(r"\[(?:[ .·…—–\-]{2,}|(?:break in text|partial letter|idiosyncratic papyrological character|lacuna|illegible)[^\]]*)\]|[—–]{2,}|\.{3,}|…|\bdesunt\b", re.I),
    "editorial_restoration_or_variant": re.compile(r"[\[〈⟨][^\]\u3009⟩〉\n]{1,120}[\]〉⟩]|[†‡]"),
    "translation_uncertainty": re.compile(r"αβέβαι|αμφίβολ|ακατάληπτ|δυσανάγνωστ|μη αναγνώσιμ|φθαρμέν|ελλιπ[έή]|αποσπασματ|unreadable|illegible|uncertain (?:reading|text|syntax)|corrupt(?:ed)? (?:reading|text)|textual (?:gap|crux)|lacuna|not fully translated|partial translation", re.I),
}
REVIEW = re.compile(r"lacuna|unreadable|illegible|corrupt|crux|uncertain|variant|defer|partial|fragmentary|unrendered|missing|excluded|source mismatch|OCR|αβέβαι|αμφίβολ|ακατάληπτ|φθαρμέν|ελλιπ|αποσπασματ|εκκρεμ|κεν[άό]|παραλλαγ", re.I)
REVIEW_KEYS = re.compile(r"critical_open|remaining_partial_refs|excluded(?:_refs)?$|unrendered_sections|deferred_refs|missing_refs|partial_refs|variant_readings|source_mismatch", re.I)
DIRECTORIES = (
    "data/translation-deltas", "data/translation-drafts", "data/translation-reviews",
    "data/editorial-corrections", "data/editorial-plans", "data/editorial-reviews",
    "data/english-edition-drafts", "data/english-edition-reviews",
    "data/english-integration-candidates", "data/english-overlays",
    "data/herodotus-editorial-reviews", "data/herodotus-audit",
    "data/thucydides-audit", "data/aristotle-gap-inventory", "data/library-audit",
    "data/source-recovery", "Hellenika.Desktop.Wpf/Editorial",
)
def load(p):
    return json.loads(p.read_bytes())

def flags(text, language):
    clean = LAYOUT.sub("", text)
    found = [name for name, rx in MARKERS.items()
             if (language != "grc" or name != "translation_uncertainty") and rx.search(clean)]
    if language == "grc" and not any(c.isalpha() for c in clean):
        found.append("no_readable_letters")
    return found

def excerpt(text, limit=240):
    return " ".join(text.split())[:limit]

def write_line(stream, obj):
    stream.write(json.dumps(obj, ensure_ascii=False, separators=(",",":"))+"\n")

def review_hits(value, pointer=(), work=None, ref=None):
    if isinstance(value, dict):
        work = value.get("work_id", value.get("workId", work))
        ref = value.get("ref", ref)
        for k, v in value.items():
            p = pointer + (str(k),)
            if REVIEW_KEYS.search(str(k)) and v not in (None, False, 0, "", [], {}):
                yield {"path": "/".join(p), "work_id":work, "ref":ref, "kind":"historical_structured_flag", "value":excerpt(json.dumps(v,ensure_ascii=False),480)}
            yield from review_hits(v,p,work,ref)
    elif isinstance(value,list):
        for i,v in enumerate(value):
            yield from review_hits(v,pointer+(str(i),),work,ref)
    elif isinstance(value,str):
        # Historic flags are not current defects; record pointer, not a fictional status.
        if REVIEW.search(value) and pointer and not pointer[-1].endswith("sha256"):
            yield {"path":"/".join(pointer),"work_id":work,"ref":ref,"kind":"historical_text_flag","value":excerpt(value)}

def scan(output, corpus):
    idx=load(ROOT/"data/translation-deltas/index.json")
    output.mkdir(parents=True,exist_ok=False)
    summary={"status":"AUTOMATED_TRIAGE_NOT_PHILOLOGICAL_CERTIFICATION",
             "baseline_pass":idx["deltas"][-1]["pass"],
             "base_sha256":idx["base_corpus_sha256"],
             "scope":"all catalogue source records, current GRC/EL/EN; historical drafts/reviews separately",
             "counts":{},"flag_counts":{},"history_counts":{},"recovered_source_records":0}
    c=collections.Counter()
    f=collections.Counter()
    h=collections.Counter()
    with tempfile.TemporaryDirectory() as tmp:
        effective=Path(tmp)/"effective.zip"
        proof=stage(corpus,effective,idx)
        summary["materialization_proof"]=proof
        with zipfile.ZipFile(corpus) as base, zipfile.ZipFile(effective) as active, \
                (output/"current-candidates.jsonl").open("w",encoding="utf-8") as findings, \
                (output/"work-coverage.jsonl").open("w",encoding="utf-8") as work_rows:
            catalogue=json.loads(active.read("catalog.json"))
            for w in catalogue["works"]:
                wid=w["id"]
                name="editions/"+w["bundle"]+".json"
                ed=json.loads(active.read(name))
                old=json.loads(base.read(name))
                originals={str(s["ref"]):s for s in old["sections"]}
                greek=ed.get("directGreek",{}).get("sections",{})
                en={str(s["ref"]):s.get("en","") or "" for s in ed.get("views",{}).get("en",[])}
                wc=collections.Counter()
                for s in ed["sections"]:
                    ref=str(s["ref"])
                    original=originals[ref]
                    grc=s.get("grc","") or ""
                    el="\n".join(b.get("text","") or "" for b in greek.get(ref,[]))
                    english=en.get(ref) or s.get("en","") or ""
                    c["catalogue_records"]+=1
                    wc["records"]+=1
                    if s.get("source_recovery"):
                        sr=s["source_recovery"]
                        assert sr["original_grc"]==original["grc"]
                        assert sr["source_grc_sha256"]==hashlib.sha256(original["grc"].encode()).hexdigest()
                        assert grc!=original["grc"] and el.strip() and english.strip()
                        c["recovered_source_records"]+=1
                    else:
                        assert grc==original["grc"], (wid,ref,"undocumented source alteration")
                    for lang,text in (("grc",grc),("el",el),("en",english)):
                        if text.strip():
                            c[lang+"_present"]+=1
                            wc[lang+"_present"]+=1
                        else:
                            c[lang+"_blank"]+=1
                            wc[lang+"_blank"]+=1
                            if lang!="grc":
                                continue
                        hits=flags(text,lang)
                        if not hits: continue
                        c[lang+"_candidate_records"]+=1
                        wc[lang+"_candidate_records"]+=1
                        f.update(lang+":"+hit for hit in hits)
                        write_line(findings,{"work_id":wid,"ref":ref,"label":s.get("label",""),
                            "language":lang,"source_sha256":hashlib.sha256(original.get("grc","").encode()).hexdigest(),
                            "flags":hits,"el_present":bool(el.strip()),"en_present":bool(english.strip()),
                            "recovered_draft":bool(s.get("source_recovery")),"excerpt":excerpt(text)})
                c["catalogue_works"]+=1
                write_line(work_rows,{"work_id":wid,**wc})
    summary["recovered_source_records"]=c["recovered_source_records"]
    with (output/"historical-flags.jsonl").open("w",encoding="utf-8") as historical:
        for folder in DIRECTORIES:
            directory=ROOT/folder
            for path in sorted(directory.rglob("*.json")):
                # The complete immutable/effective corpus has already been scanned above.
                # Historical source exports remain searchable, but do not inflate current counts.
                data=load(path)
                h["files_scanned"]+=1
                for hit in review_hits(data):
                    h[hit["kind"]]+=1
                    write_line(historical,{"file":str(path.relative_to(ROOT)),**hit})
        for path in sorted((ROOT/"docs").rglob("*.md")):
            if not re.search(r"editorial|translation|critical|audit|source|review|handoff",path.name,re.I):
                continue
            h["documents_scanned"]+=1
            for n,line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(),1):
                if REVIEW.search(line):
                    h["historical_document_flag"]+=1
                    write_line(historical,{"file":str(path.relative_to(ROOT)),"line":n,"kind":"historical_document_flag","value":excerpt(line,480)})
    summary["counts"]=dict(c)
    summary["flag_counts"]=dict(f)
    summary["history_counts"]=dict(h)
    (output/"summary.json").write_text(json.dumps(summary,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(summary,ensure_ascii=False,indent=2))

def self_test():
    assert not flags("[ln_5]ἄνθρωπος [spk_α]", "grc")
    assert "explicit_lacuna" in flags("ἄνθρωπος [— —]", "grc")
    assert "editorial_restoration_or_variant" in flags("κιθ[ά]ρω[ι]", "grc")
    assert "translation_uncertainty" in flags("Αβέβαιη σύνταξη", "el")
    assert "replacement_character" in flags("\ufffd", "en")
    assert "no_readable_letters" in flags("[ln_1] ---", "grc")
    assert any(h["kind"]=="historical_structured_flag" for h in review_hits({"work_id":"x","deferred_refs":["1"]}))
    print("Source triage synthetic tests passed")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--output",type=Path)
    p.add_argument("--corpus",type=Path,default=ROOT/BASE_NAME)
    p.add_argument("--self-test",action="store_true")
    args=p.parse_args()
    if args.self_test: self_test()
    if args.output: scan(args.output,args.corpus)
    elif not args.self_test: p.error("--output or --self-test required")
