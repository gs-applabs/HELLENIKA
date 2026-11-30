#!/usr/bin/env python3
"""Read-only inventory of missing Aristotle Greek translations from the exact Git corpus.

The input corpus and indexed deltas are verified before any report is emitted.
Never write to the base corpus, master, index or translation files.
"""
import argparse
import hashlib
import json
from pathlib import Path
import zipfile

from apply_translation_deltas import stage

ROOT = Path(__file__).resolve().parents[1]
def write_json(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    idx_path = ROOT / "data/translation-deltas/index.json"
    raw_index = idx_path.read_bytes()
    idx = json.loads(raw_index)
    corpus = ROOT / "Hellenika.Desktop.Wpf/Data/hellenika-content.zip"
    proof = stage(corpus, None, idx, verify_only=True)
    if args.output.exists():
        raise ValueError("Output must be a new directory")
    indexed = {}
    for item in idx["deltas"]:
        indexed.setdefault(item["work_id"], set()).update(item["refs"])
    works = []
    missing_total = total = covered_total = 0
    with zipfile.ZipFile(corpus) as z:
        catalog = json.loads(z.read("catalog.json"))
        for work in catalog["works"]:
            if work["author"] != "hgw":
                continue
            wid = work["id"]
            edition_file = "editions/" + work["bundle"] + ".json"
            ed = json.loads(z.read(edition_file))
            sections = ed["sections"]
            source = {str(s["ref"]): s for s in sections}
            if len(source) != len(sections):
                raise ValueError("Duplicate refs: " + wid)
            base = set(ed.get("directGreek", {}).get("sections", {}))
            delta = indexed.get(wid, set())
            if base & delta or (base | delta) - source.keys():
                raise ValueError("Invalid coverage: " + wid)
            covered = base | delta
            gaps = []
            for ref, s in source.items():
                if ref in covered:
                    continue
                grc = s["grc"]
                if not grc.strip():
                    raise ValueError("Empty source: " + wid + "/" + ref)
                gaps.append({"ref": ref, "label": s["label"],
                             "source_grc_sha256": hashlib.sha256(grc.encode("utf-8")).hexdigest(),
                             "grc_characters": len(grc), "grc": grc})
            expected = work["translationCoverage"]["el"]
            if len(source) != expected["total"] or len(base) != expected["translated"]:
                raise ValueError("Catalogue count mismatch: " + wid)
            info = {"work_id": wid, "edition_file": edition_file,
                    "title": work.get("titleGreek") or work.get("titleEl") or work.get("title") or wid,
                    "total": len(source), "base_covered": len(base),
                    "indexed_covered": len(delta), "covered": len(covered), "missing": len(gaps),
                    "missing_refs": [x["ref"] for x in gaps]}
            if gaps:
                info["source_files"] = []
            works.append((info, gaps))
            total += len(source)
            covered_total += len(covered)
            missing_total += len(gaps)
    counts = idx["effective_counts"]
    if total != counts["aristotle_total"] or covered_total != counts["aristotle_el"] or missing_total != total-covered_total:
        raise ValueError("Aristotle aggregate count mismatch")
    args.output.mkdir(parents=True)
    common = {"pass": proof["pass"], "base_pass": idx["base_pass"],
              "base_corpus_sha256": idx["base_corpus_sha256"],
              "base_master_sha256": idx["base_master_sha256"],
              "index_sha256": hashlib.sha256(raw_index).hexdigest()}
    works.sort(key=lambda pair: (pair[0]["missing"] == 0, pair[0]["missing"], pair[0]["work_id"]))
    for info, gaps in works:
        if gaps:
            # Small deterministic shards allow API readers to retrieve exact source
            # without a >1 MiB file or repeated offline archive transfers.
            chunks = []
            chunk = []
            size = 0
            for entry in gaps:
                entry_bytes = len(json.dumps(entry, ensure_ascii=False).encode("utf-8"))
                if chunk and (len(chunk) >= 30 or size + entry_bytes > 160000):
                    chunks.append(chunk)
                    chunk, size = [], 0
                chunk.append(entry)
                size += entry_bytes
            if chunk:
                chunks.append(chunk)
            for i, entries in enumerate(chunks, 1):
                name = f'{info["work_id"]}-{i:03d}.json'
                payload = {**common, "work_id": info["work_id"],
                           "edition_file": info["edition_file"],
                           "title": info["title"], "part": i, "entries": entries}
                write_json(args.output / name, payload)
                info["source_files"].append({"path": name,
                    "count": len(entries), "first_ref": entries[0]["ref"],
                    "last_ref": entries[-1]["ref"],
                    "sha256": hashlib.sha256((args.output / name).read_bytes()).hexdigest()})
    report = {**common, "status": "VERIFIED_CANONICAL_GAPS", "total": total,
              "covered": covered_total, "missing": missing_total,
              "works_with_gaps": sum(bool(gaps) for _, gaps in works),
              "works": [info for info, _ in works]}
    write_json(args.output / "index.json", report)
    print(json.dumps({k: v for k, v in report.items() if k != "works"}, ensure_ascii=False))
    for info, gaps in works:
        if gaps:
            print(info["work_id"], info["title"], "missing", info["missing"], "first", gaps[0]["ref"])

if __name__ == "__main__":
    main()
