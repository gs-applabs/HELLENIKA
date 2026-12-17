#!/usr/bin/env python3
"""Source-bound promotion of complete Herodotus translations to the Git runtime index.

Reconstruct the immutable corpus using the repository's existing offline-data tools.
Default: read-only report. --apply: write a new P*.json delta and index, verify
with the same production materializer, and restore the old index on failure.
Commit both changed files together from a current Git checkout. Never force-push.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import tempfile
import zipfile

from apply_translation_deltas import ROOT, BASE_NAME, stage, require
from audit_herodotus_chapter_alignment import audit_section_candidates, WORK

INDEX = ROOT / "data/translation-deltas/index.json"
SAFE = {"EXACT_SOURCE_MATCH", "WHITESPACE_ONLY_MATCH"}

def encode(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")

def git_blob(data):
    return hashlib.sha1(b"blob " + str(len(data)).encode("ascii") + b"\0" + data).hexdigest()

def select_entries(source, indexed, audits, root=ROOT):
    selected, residuals, packages = {}, [], {}
    for group in audits:
        path = root / group["file"]
        raw = path.read_bytes()
        doc = json.loads(raw)
        rows = {str(e["ref"]): e for e in doc["entries"]}
        require(len(rows) == len(doc["entries"]), "Duplicate candidate refs: " + group["file"])
        for a in group["records"]:
            ref, status = a["ref"], a["status"]
            if ref in indexed:
                continue
            if status not in SAFE:
                residuals.append(dict(ref=ref, status=status, file=group["file"]))
                continue
            e = rows[ref]
            rendering = str(e.get("rendering_status", "")).upper()
            require(not any(word in rendering for word in ("ABRIDGED", "SUMMARY", "PARTIAL")),
                    "Partial candidate cannot be activated: " + ref)
            require(ref not in selected and ref in source, "Overlapping/unknown candidate: " + ref)
            require(isinstance(e.get("modern_greek"), str) and e["modern_greek"].strip(),
                    "Empty translation: " + ref)
            canonical = source[ref]["grc"]
            require(" ".join(e["source_grc"].split()) == " ".join(canonical.split()),
                    "Stale source proof: " + ref)
            require(hashlib.sha256(canonical.encode("utf-8")).hexdigest() == a["source_grc_sha256"]
                    and len(canonical) == a["grc_characters"]
                    and source[ref]["label"] == a["label"], "Stale canonical metadata: " + ref)
            row = dict(ref=ref, label=a["label"], grc_characters=a["grc_characters"],
                       source_grc_sha256=a["source_grc_sha256"], modern_greek=e["modern_greek"],
                       requires_philological_review=True,
                       review_status="SELF_REVIEWED" if e.get("requires_philological_review") is False
                       else "ASSISTANT_REVIEW_PENDING", candidate_git_blob=git_blob(raw),
                       candidate_file=group["file"])
            if e.get("editorial_markup"):
                row["editorial_markup"] = e["editorial_markup"]
            if doc.get("source_git_blob"):
                row["source_git_blob"] = doc["source_git_blob"]
            selected[ref] = row
            packages[group["file"]] = packages.get(group["file"], 0) + 1
    return [selected[ref] for ref in source if ref in selected], residuals, packages

def read_source(corpus, idx):
    stage(corpus, None, idx, verify_only=True)
    with zipfile.ZipFile(corpus) as z:
        catalog = json.loads(z.read("catalog.json"))
        work = next(w for w in catalog["works"] if w["id"] == WORK)
        name = "editions/" + work["bundle"] + ".json"
        ed = json.loads(z.read(name))
    source = {str(r["ref"]): r for r in ed["sections"]}
    require(len(source) == len(ed["sections"]), "Duplicate canonical ref")
    indexed = set(ed.get("directGreek", {}).get("sections", {}))
    for delta in idx["deltas"]:
        if delta["work_id"] == WORK:
            for ref in delta["refs"]:
                require(ref not in indexed, "Duplicate active ref: " + ref)
                indexed.add(ref)
    require(indexed <= set(source), "Unknown active ref")
    return name, source, indexed

def atomic_write(path, data):
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as temp:
        tmp = Path(temp.name)
        try:
            temp.write(data)
            temp.flush()
            os.fsync(temp.fileno())
        except Exception:
            tmp.unlink(missing_ok=True)
            raise
    try:
        os.replace(tmp, path)
    finally:
        tmp.unlink(missing_ok=True)

def promote(corpus, apply=False):
    old_index = INDEX.read_bytes()
    idx = json.loads(old_index)
    name, source, indexed = read_source(corpus, idx)
    audits = audit_section_candidates(source, indexed)
    entries, residuals, packages = select_entries(source, indexed, audits)
    words = sum(len(e["modern_greek"].split()) for e in entries)
    report = dict(new_el=len(entries), words=words, residuals=residuals, packages=packages,
                  active_herodotus=len(indexed), canonical_total=len(source), applied=False)
    if not apply or not entries:
        return report
    number = idx["deltas"][-1]["pass"] + 1 if idx["deltas"] else idx["base_pass"] + 1
    path = INDEX.parent / f"P{number}.json"
    lock = INDEX.parent / ".herodotus-promotion.lock"
    with lock.open("xb"):
        pass
    created = False
    index_written = False
    try:
        require(INDEX.read_bytes() == old_index, "Concurrent index change; rerun")
        require(not path.exists(), "Refusing to overwrite an existing delta")
        delta = {"format": "HELLENIKA translation delta v1", "pass": number,
                 "base_pass": idx["base_pass"], "base_master_sha256": idx["base_master_sha256"],
                 "base_commit": idx["base_commit"], "work_id": WORK, "edition_file": name,
                 "source_corpus_sha256": idx["base_corpus_sha256"], "language": "el",
                 "status": "TRANSLATED_DRAFT_UNREVIEWED",
                 "source_alignment": "EXACT_OR_WHITESPACE_ONLY_CANONICAL_MATCH; AUTHORIAL_REVIEW_ONLY; LEGACY_LOADER_STATUS",
                 "source_provenance": {"edition": "A. D. Godley, Perseus Digital Library, Tufts University",
                     "credit": "https://www.perseus.tufts.edu/", "license": "CC BY-SA 4.0"},
                 "entries": entries}
        pins = sorted({e["source_git_blob"] for e in entries if e.get("source_git_blob")})
        if len(pins) == 1:
            delta["source_pin"] = pins[0]
        raw = encode(delta)
        idx["deltas"].append({"path": path.relative_to(ROOT).as_posix(), "work_id": WORK,
                             "refs": [e["ref"] for e in entries], "new_el": len(entries),
                             "words": words, "pass": number, "git_blob": git_blob(raw)})
        idx["effective_counts"]["el"] += len(entries)
        idx["continuation_note"] += (f" P{number}: {len(entries)} source-bound Herodotus entries activated;"
                                    " authorial review tracked separately; global queue unchanged.")
        with path.open("xb") as stream:
            created = True
            stream.write(raw)
        atomic_write(INDEX, encode(idx))
        index_written = True
        stage(corpus, None, idx, verify_only=True)
    except BaseException:
        if index_written:
            atomic_write(INDEX, old_index)
        if created:
            path.unlink(missing_ok=True)
        raise
    finally:
        lock.unlink(missing_ok=True)
    report.update(applied=True, pass_number=number, path=str(path.relative_to(ROOT)),
                  active_herodotus=len(indexed) + len(entries))
    return report

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--corpus", type=Path, default=ROOT / BASE_NAME)
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    print(json.dumps(promote(args.corpus, args.apply), ensure_ascii=False, indent=2))
