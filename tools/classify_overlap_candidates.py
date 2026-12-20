#!/usr/bin/env python3
"""Read-only classification of overlap candidates; never remove text.

Exact normalized Greek source identity can explain repeated translations but is
not proof that an overlap is editorially legitimate. Different sources with
identical translations are a high-priority review queue, not proven defects.
Partial fingerprint groups are classified by location only, not treated as
verified matching passages. Retain all original scan evidence.
"""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import tempfile
import zipfile

from audit_translation_text_overlaps import words


def rows(path):
    with path.open(encoding="utf-8") as f:
        for line in f:
            if line.strip():
                yield json.loads(line)


def key(loc):
    return str(loc["work_id"]), str(loc["ref"])


def scope(locs, works, truncated=False):
    ids = {key(x)[0] for x in locs}
    if not ids:
        return "missing_locations"
    if truncated:
        return "truncated_scope_unknown"
    if len(ids) == 1:
        return "within_work"
    authors = {works.get(w, {}).get("author") for w in ids}
    if None in authors:
        return "cross_work_author_unknown"
    return "same_author_cross_work" if len(authors) == 1 else "cross_author"


def source_hashes(z, works, wanted):
    result = {}
    for wid, refs in wanted.items():
        w = works.get(wid)
        if w is None:
            continue
        ed = json.loads(z.read("editions/" + w["bundle"] + ".json"))
        for s in ed.get("sections", []):
            ref = str(s["ref"])
            if ref not in refs:
                continue
            k = wid, ref
            if k in result:
                raise ValueError("Duplicate source identity: " + str(k))
            tokens = words(s.get("grc", ""))
            result[k] = hashlib.sha256(" ".join(tokens).encode("utf-8")).hexdigest() if tokens else None
    return result


def source_relation(locs, hashes):
    values = [hashes.get(key(loc)) for loc in locs]
    if not values or any(v is None for v in values):
        return "source_missing_or_empty"
    n = len(set(values))
    if n == 1:
        return "same_normalized_source"
    if n == len(values):
        return "all_sources_distinct"
    return "mixed_same_and_distinct_sources"


def run(corpus, evidence, out):
    out.mkdir(parents=True, exist_ok=True)
    summary = {"format": "HELLENIKA overlap classification v1",
               "status": "AUTOMATED_TRIAGE_NOT_PHILOLOGICAL_CERTIFICATION",
               "policy": "No automatic deletion. Source identity uses accent/case/punctuation-normalized Greek tokens. Partial scopes are location classifications only.",
               "languages": {}}
    with zipfile.ZipFile(corpus) as z:
        works = {w["id"]: w for w in json.loads(z.read("catalog.json"))["works"]}
        wanted = defaultdict(set)
        for lang in ("el", "en"):
            for g in rows(evidence / (lang + "-exact.jsonl")):
                for loc in g["locations"]:
                    wid, ref = key(loc)
                    wanted[wid].add(ref)
        hashes = source_hashes(z, works, wanted)
        summary["translation_source_refs_requested"] = sum(len(v) for v in wanted.values())
        summary["translation_source_refs_nonempty"] = sum(v is not None for v in hashes.values())
        for lang in ("grc", "el", "en"):
            counts = Counter()
            rels = Counter()
            partial = Counter()
            with (out / (lang + "-exact-classified.jsonl")).open("w", encoding="utf-8") as f, \
                 (out / (lang + "-exact-priority.jsonl")).open("w", encoding="utf-8") as priority:
                for g in rows(evidence / (lang + "-exact.jsonl")):
                    locs = g["locations"]
                    if g["count"] != len(locs) or len({key(loc) for loc in locs}) != len(locs):
                        raise ValueError("Invalid exact-group identities")
                    sc = scope(locs, works)
                    counts[sc] += 1
                    g["location_scope"] = sc
                    if lang != "grc":
                        rel = source_relation(locs, hashes)
                        rels[rel] += 1
                        g["source_relation"] = rel
                        g["review_priority"] = "HIGH" if rel != "same_normalized_source" else "CONTEXT"
                    else:
                        g["review_priority"] = "CONTEXT"
                    line = json.dumps(g, ensure_ascii=False) + "\n"
                    f.write(line)
                    if g["review_priority"] == "HIGH":
                        priority.write(line)
            with (out / (lang + "-partial-classified.jsonl")).open("w", encoding="utf-8") as f:
                for g in rows(evidence / (lang + "-partial.jsonl")):
                    sc = scope(g["locations"], works, g.get("locations_truncated", False))
                    partial[sc] += 1
                    g["location_scope"] = sc
                    f.write(json.dumps(g, ensure_ascii=False) + "\n")
            summary["languages"][lang] = {
                "exact_group_count": sum(counts.values()), "exact_location_scope": dict(counts),
                "exact_translation_source_relation": dict(rels),
                "exact_translation_high_priority_groups": sum(v for k, v in rels.items() if k != "same_normalized_source"),
                "partial_fingerprint_group_count": sum(partial.values()), "partial_location_scope": dict(partial)}
    original = json.loads((evidence / "summary.json").read_text(encoding="utf-8"))
    for lang, totals in summary["languages"].items():
        if totals["exact_group_count"] != original["languages"][lang]["exact_duplicate_groups"] or \
           totals["partial_fingerprint_group_count"] != original["languages"][lang]["partial_fingerprint_groups"]:
            raise ValueError("Classification did not account for every candidate group: " + lang)
    (out / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False, indent=2))


def self_test():
    with tempfile.TemporaryDirectory() as t:
        root = Path(t)
        corpus = root / "corpus.zip"
        works = [{"id": "a", "author": "x", "bundle": "a"}, {"id": "b", "author": "y", "bundle": "b"}]
        with zipfile.ZipFile(corpus, "w") as z:
            z.writestr("catalog.json", json.dumps({"works": works}))
            z.writestr("editions/a.json", json.dumps({"sections": [{"ref": "1", "grc": "Ἀθήνα"}, {"ref": "2", "grc": "ΑΘΗΝΑ"}]}))
            z.writestr("editions/b.json", json.dumps({"sections": [{"ref": "1", "grc": "Σπάρτη"}]}))
        locations = [{"work_id": "a", "ref": "1"}, {"work_id": "a", "ref": "2"}, {"work_id": "b", "ref": "1"}]
        with zipfile.ZipFile(corpus) as z:
            h = source_hashes(z, {w["id"]: w for w in works}, {"a": {"1", "2"}, "b": {"1"}})
        assert source_relation(locations[:2], h) == "same_normalized_source"
        assert source_relation(locations[::2], h) == "all_sources_distinct"
        assert source_relation(locations, h) == "mixed_same_and_distinct_sources"
        assert source_relation([{"work_id": "b", "ref": "2"}], h) == "source_missing_or_empty"
        assert scope(locations, {w["id"]: w for w in works}) == "cross_author"
        assert scope(locations, {}, True) == "truncated_scope_unknown"
    print("Overlap classification self-test PASS")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--self-test", action="store_true")
    p.add_argument("--corpus", type=Path)
    p.add_argument("--evidence", type=Path)
    p.add_argument("--output", type=Path)
    a = p.parse_args()
    if a.self_test:
        self_test()
    elif a.corpus and a.evidence and a.output:
        run(a.corpus, a.evidence, a.output)
    else:
        p.error("--corpus, --evidence and --output required")
