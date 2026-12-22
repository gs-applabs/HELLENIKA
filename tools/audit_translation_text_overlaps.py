#!/usr/bin/env python3
"""Read-only overlap candidate audit of the verified materialized production corpus.
Exact duplicate sections (>=12 words) and winnowed matching 32-word spans.
A hit is a review candidate, not an instruction to delete legitimate quotations,
parallel editions, repeated formulae or translations.
"""
import argparse
from collections import defaultdict, deque
import hashlib
import json
from pathlib import Path
import re
import sqlite3
import tempfile
import unicodedata
import zipfile

MASK = (1 << 64) - 1
K, W, BASE = 16, 17, 1000003
POWER = pow(BASE, K - 1, 1 << 64)

def words(s):
    s = re.sub(r"\[\d+\]", " ", s)
    s = unicodedata.normalize("NFD", s.casefold())
    s = "".join(c for c in s if not unicodedata.combining(c))
    return re.findall(r"[^\W\d_]+", s, flags=re.UNICODE)

def fingerprints(ts):
    if len(ts) < K + W - 1:
        return set()
    hashes = [int.from_bytes(hashlib.blake2b(t.encode("utf-8"), digest_size=8).digest(), "big") for t in ts]
    h = 0
    for v in hashes[:K]:
        h = (h * BASE + v) & MASK
    queue = deque()
    found = set()
    last = -1
    for i in range(len(hashes) - K + 1):
        if i:
            h = (((h - hashes[i - 1] * POWER) & MASK) * BASE + hashes[i + K - 1]) & MASK
        while queue and queue[-1][1] >= h:
            queue.pop()
        queue.append((i, h))
        while queue[0][0] <= i - W:
            queue.popleft()
        if i >= W - 1 and queue[0][0] != last:
            last, minimum = queue[0]
            found.add(minimum.to_bytes(8, "big"))
    return found

def records(z, language):
    catalog = json.loads(z.read("catalog.json"))
    for w in catalog["works"]:
        wid = w["id"]
        e = json.loads(z.read("editions/" + w["bundle"] + ".json"))
        if language == "el":
            for ref, blocks in e.get("directGreek", {}).get("sections", {}).items():
                yield wid, str(ref), " ".join(b.get("text", "") for b in blocks)
        elif language == "grc":
            for s in e.get("sections", []):
                yield wid, str(s["ref"]), s.get("grc", "")
        else:
            views = defaultdict(list)
            for s in e.get("views", {}).get("en", []):
                if s.get("en", "").strip():
                    views[str(s["ref"])].append(s["en"])
            for s in e.get("sections", []):
                ref = str(s["ref"])
                if ref not in views and s.get("en", "").strip():
                    views[ref].append(s["en"])
            for ref, texts in views.items():
                yield wid, ref, " ".join(texts)

def audit_language(z, language, output):
    totals = {"sections": 0, "empty": 0, "words": 0, "shorter_than_12": 0,
              "fingerprinted_sections": 0, "duplicate_key_count": 0,
              "exact_duplicate_groups": 0, "partial_fingerprint_groups": 0}
    seen = set()
    exact = defaultdict(list)
    with tempfile.TemporaryDirectory(prefix="hellenika-overlap-") as tmp:
        db = sqlite3.connect(Path(tmp) / "overlap.sqlite")
        try:
            db.execute("PRAGMA journal_mode=OFF")
            db.execute("PRAGMA synchronous=OFF")
            db.execute("CREATE TABLE fp (digest BLOB NOT NULL, sid INTEGER NOT NULL)")
            locations = []
            batch = []
            for wid, ref, value in records(z, language):
                key = (wid, ref)
                if key in seen:
                    totals["duplicate_key_count"] += 1
                    continue
                seen.add(key)
                ts = words(value)
                sid = len(locations)
                locations.append(key)
                totals["sections"] += 1
                totals["words"] += len(ts)
                if not ts:
                    totals["empty"] += 1
                if len(ts) < 12:
                    totals["shorter_than_12"] += 1
                else:
                    digest = hashlib.sha256(" ".join(ts).encode("utf-8")).hexdigest()
                    exact[digest].append(sid)
                fs = fingerprints(ts)
                if fs:
                    totals["fingerprinted_sections"] += 1
                    batch.extend((d, sid) for d in fs)
                if len(batch) >= 50000:
                    db.executemany("INSERT INTO fp VALUES (?, ?)", batch)
                    batch.clear()
            if batch:
                db.executemany("INSERT INTO fp VALUES (?, ?)", batch)
            db.commit()
            def loc(sid):
                return {"work_id": locations[sid][0], "ref": locations[sid][1]}
            with (output / (language + "-exact.jsonl")).open("w", encoding="utf-8") as f:
                for digest, sids in exact.items():
                    if len(sids) > 1:
                        totals["exact_duplicate_groups"] += 1
                        f.write(json.dumps({"sha256": digest, "count": len(sids),
                            "locations": [loc(s) for s in sids]}, ensure_ascii=False) + "\n")
            db.execute("CREATE INDEX fp_digest ON fp(digest)")
            with (output / (language + "-partial.jsonl")).open("w", encoding="utf-8") as f:
                # A shared rolling fingerprint is only a candidate, not proof.
                # Preserve all groups, but cap the displayed locations per group.
                for digest, n in db.execute("SELECT digest, count(*) FROM fp GROUP BY digest HAVING count(*) > 1"):
                    totals["partial_fingerprint_groups"] += 1
                    rows = db.execute("SELECT sid FROM fp WHERE digest=? LIMIT 100", (digest,))
                    f.write(json.dumps({"fingerprint": digest.hex(), "count": n,
                        "locations": [loc(sid) for (sid,) in rows],
                        "locations_truncated": n > 100}, ensure_ascii=False) + "\n")
        finally:
            db.close()
    return totals

def self_test():
    assert words("Ἀθήνα, ΑΘΗΝΑ [15]") == ["αθηνα", "αθηνα"]
    common = ["shared" + chr(97 + i // 26) + chr(97 + i % 26) for i in range(32)]
    assert fingerprints(["before"] * 9 + common + ["after"] * 5) & fingerprints(["prefix"] * 2 + common + ["suffix"] * 19)
    assert not fingerprints(["one"] * 31)
    print("Overlap algorithm self-test PASS")

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--corpus", type=Path)
    p.add_argument("--output", type=Path)
    p.add_argument("--self-test", action="store_true")
    a = p.parse_args()
    if a.self_test:
        self_test()
        return
    if not a.corpus or not a.output:
        p.error("--corpus and --output are required")
    a.output.mkdir(parents=True, exist_ok=True)
    summary = {"format": "HELLENIKA production overlap triage v1", "scope": "materialized grc, el, en; each language separately",
               "minimum_exact_words": 12, "guaranteed_shared_span_candidate_words": K + W - 1,
               "status": "AUTOMATED_CANDIDATES_NOT_PHILOLOGICAL_CERTIFICATION", "languages": {}}
    with zipfile.ZipFile(a.corpus) as z:
        if len(z.namelist()) != len(set(z.namelist())):
            raise ValueError("Duplicate archive members")
        for lang in ("grc", "el", "en"):
            summary["languages"][lang] = audit_language(z, lang, a.output)
            (a.output / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    if any(v["duplicate_key_count"] for v in summary["languages"].values()):
        raise SystemExit("Duplicate section identity detected; inspect evidence")

if __name__ == "__main__":
    main()
