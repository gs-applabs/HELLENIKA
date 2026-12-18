#!/usr/bin/env python3
"""Materialize committed Greek translation deltas into a separate offline corpus.
The published binary base and its manifest are never modified. Python 3.11+.
"""
import argparse
import copy
import hashlib
import json
from pathlib import Path
import tempfile
import zipfile
from english_overlay import active_rows, merge_views, entry_attribution

ROOT = Path(__file__).resolve().parents[1]
BASE_NAME = "Hellenika.Desktop.Wpf/Data/hellenika-content.zip"

def require(ok, message):
    if not ok:
        raise ValueError(message)

def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()

def encode(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")

def load(path):
    return json.loads(path.read_text(encoding="utf-8"))

def sha(data):
    return hashlib.sha256(data).hexdigest()

def coverage(edition):
    el = edition.get("directGreek", {}).get("sections", {})
    en = {str(s["ref"]) for s in edition.get("views", {}).get("en", []) if s.get("en", "").strip()}
    en |= {str(s["ref"]) for s in edition.get("sections", []) if s.get("en", "").strip()}
    require(all(any(b.get("text", "").strip() for b in rows) for rows in el.values()), "Empty Greek block")
    return len(el), len(en)

def apply_editorial_corrections(editions, bindings, documents, corpus_hash):
    """Apply only exact, indexed draft replacements; validate the entire batch before mutation."""
    pending = {}
    for doc in documents:
        require(doc["format"] == "HELLENIKA editorial correction overlay v1" and
                doc["status"] == "AI_REVIEWED_DRAFT" and doc["base_corpus_sha256"] == corpus_hash,
                "Invalid editorial correction base or format")
        for entry in doc["entries"]:
            key = (entry["work_id"], entry["ref"])
            require(key in bindings and key not in pending, "Unknown or overlapping editorial target: " + str(key))
            name, label, fingerprint, delta_pass, blob = bindings[key]
            require((label, fingerprint, delta_pass, blob) ==
                    (entry["label"], entry["source_grc_sha256"], entry["delta_pass"], entry["delta_git_blob"]),
                    "Editorial source or delta mismatch: " + str(key))
            rows = editions[name]["directGreek"]["sections"][key[1]]
            require(len(rows) == 1 and rows[0]["text"] == entry["original_el"] and
                    rows[0].get("requires_philological_review") is True and
                    isinstance(entry["revised_el"], str) and entry["revised_el"].strip() and
                    entry["revised_el"] != entry["original_el"], "Invalid editorial text: " + str(key))
            pending[key] = (name, entry["revised_el"])
    for key, (name, text) in pending.items():
        editions[name]["directGreek"]["sections"][key[1]][0]["text"] = text
    return len(pending)


def apply_base_corrections(editions, originals, works, document, corpus_hash):
    """Replace only source-bound existing translations, without changing source or coverage."""
    require(document["format"] == "HELLENIKA base editorial correction v1"
            and document["status"] == "AI_REVIEWED_DRAFT"
            and document["base_corpus_sha256"] == corpus_hash, "Invalid base editorial correction")
    pending = []
    seen = set()
    for entry in document["entries"]:
        wid, ref = entry["work_id"], entry["ref"]
        key = (wid, ref)
        require(key not in seen and wid in works, "Duplicate or unknown base correction")
        seen.add(key)
        name = "editions/" + works[wid]["bundle"] + ".json"
        base = originals[name]
        edition = editions[name]
        src = [s for s in base["sections"] if str(s["ref"]) == ref]
        require(len(src) == 1 and src[0]["label"] == entry["label"]
                and sha(src[0]["grc"].encode("utf-8")) == entry["source_grc_sha256"], "Base editorial source mismatch")
        require("greek" in entry or "english" in entry, "Empty base correction")
        if "greek" in entry:
            g = entry["greek"]
            old = base["directGreek"]["sections"][ref]
            current = edition["directGreek"]["sections"][ref]
            fields = lambda rows: [{k: b[k] for k in ("start", "end", "text")} for b in rows]
            require(fields(old) == g["original_blocks"] == fields(current)
                    and len(old) == len(g["revised_blocks"])
                    and g["original_blocks"] != g["revised_blocks"], "Stale base Greek text")
            for a, b in zip(g["original_blocks"], g["revised_blocks"]):
                require(a["start"] == b["start"] and a["end"] == b["end"]
                        and isinstance(b["text"], str) and b["text"].strip(), "Invalid Greek block replacement")
            pending.append(("el", current, g["revised_blocks"], entry))
        if "english" in entry:
            e = entry["english"]
            views = [v for v in base.get("views", {}).get("en", []) if str(v["ref"]) == ref]
            active = [v for v in edition.get("views", {}).get("en", []) if str(v["ref"]) == ref]
            require(len(views) <= 1 and active == views, "Stale base English view")
            origin = "view" if views else "section"
            old = views[0].get("en", "") if views else src[0].get("en", "")
            require(origin == e["origin"] and old == e["original"] and old.strip()
                    and isinstance(e["revised"], str) and e["revised"].strip()
                    and e["revised"] != old, "Stale or invalid base English text")
            attribution = entry_attribution(entry, "base correction") if entry.get("source_provenance") is not None else {}
            pending.append(("en", edition, (ref, e, views, attribution), entry))
    for language, target, revised, entry in pending:
        if language == "el":
            for block, new in zip(target, revised):
                if block["text"] != new["text"]:
                    block["text"] = new["text"]
                    block["requires_philological_review"] = True
                    block["status"] = "AI_REVIEWED_DRAFT"
        else:
            ref, e, views, attribution = revised
            rows = target.setdefault("views", {}).setdefault("en", [])
            match = next((v for v in rows if str(v["ref"]) == ref), None)
            if match is None:
                match = {"ref": ref, "label": entry["label"], "source": "Existing English translation; HELLENIKA editorial revision"}
                rows.append(match)
            match.update(en=e["revised"], status="AI_REVIEWED_DRAFT", requires_philological_review=True)
            match.update(attribution)
            if entry.get("editorial_note"):
                match["editorial_note"] = entry["editorial_note"]
    return len(pending)


def apply_work_title_corrections(works, bindings, corrections):
    """Correct titles only after validating identity against every source-bound draft."""
    pending = []
    seen = set()
    for entry in corrections:
        wid = entry["work_id"]
        require(wid not in seen and wid in works, "Duplicate or unknown title correction")
        seen.add(wid)
        work = works[wid]
        require(work["bundle"] == entry["bundle"] and work["title"] == entry["original_title"],
                "Stale title correction")
        require(entry["revised_title"].strip() and entry["revised_title"] != entry["original_title"]
                and entry["revised_english_title"].strip(), "Invalid corrected title")
        anchors = entry["source_refs"]
        refs = {a["ref"] for a in anchors}
        require(len(refs) == len(anchors) == work["translationCoverage"]["el"]["total"]
                and len(refs) > 0, "Incomplete title correction anchors")
        for a in anchors:
            key = (wid, a["ref"])
            require(key in bindings and bindings[key][0] == "editions/" + entry["bundle"] + ".json"
                    and bindings[key][1:3] == (a["label"], a["source_grc_sha256"]),
                    "Title correction source mismatch")
        require(entry["source_references"] and all(url.startswith("https://") for url in entry["source_references"]),
                "Missing title correction evidence")
        pending.append((work, entry))
    for work, entry in pending:
        work["title"] = entry["revised_title"]
        work["en"] = entry["revised_english_title"]
    return len(pending)


def stage(corpus, output, index, verify_only=False):
    require(verify_only or output is not None, "Separate output required")
    require(output is None or (output.resolve() != corpus.resolve() and not output.exists()), "Refusing to overwrite")
    base_manifest = load(ROOT / "data/consolidated-manifest.json")
    require(digest(corpus) == base_manifest[BASE_NAME] == index["base_corpus_sha256"], "Wrong binary corpus base")
    require(digest(ROOT / "data/translation-master.zip") == index["base_master_sha256"], "Wrong binary translation MASTER base")
    changes = {}
    seen = set()
    bindings = {}
    added = 0
    with zipfile.ZipFile(corpus) as z:
        names = z.namelist()
        require(len(names) == len(set(names)) and z.testzip() is None, "Invalid base ZIP")
        catalog = json.loads(z.read("catalog.json"))
        works = {w["id"]: w for w in catalog["works"]}
        require(len(works) == len(catalog["works"]), "Duplicate catalog ID")
        editions = {}
        last_pass = index["base_pass"]
        for item in index["deltas"]:
            path = ROOT / item["path"]
            raw = path.read_bytes()
            # Git blob identity, checked independently of textual newline settings.
            require(hashlib.sha1(b"blob " + str(len(raw)).encode() + b"\0" + raw).hexdigest() == item["git_blob"], "Delta blob mismatch: " + item["path"])
            d = json.loads(raw)
            require(d["pass"] == item["pass"] == last_pass + 1 and d["base_pass"] == index["base_pass"], "Unexpected pass sequence")
            require(d["base_master_sha256"] == index["base_master_sha256"] and d["source_corpus_sha256"] == index["base_corpus_sha256"], "Wrong delta base")
            require(d["language"] == "el" and d["status"] == "TRANSLATED_DRAFT_UNREVIEWED", "Unsupported language/status")
            require(len(d["entries"]) == item["new_el"], "Delta count mismatch")
            wid = d["work_id"]
            w = works[wid]
            name = "editions/" + w["bundle"] + ".json"
            require(wid == item["work_id"] and name == d["edition_file"], "Edition identity mismatch")
            if name not in editions:
                editions[name] = json.loads(z.read(name))
            ed = editions[name]
            source = {str(s["ref"]): s for s in ed["sections"]}
            require(len(source) == len(ed["sections"]), "Duplicate source ref")
            greek = ed.setdefault("directGreek", {}).setdefault("sections", {})
            before = len(greek)
            for e in d["entries"]:
                ref = e["ref"]
                key = (wid, ref)
                require(key not in seen and ref not in greek, "Duplicate or existing translation: " + str(key))
                seen.add(key)
                s = source[ref]
                require(s["label"] == e["label"] and len(s["grc"]) == e["grc_characters"], "Source identity mismatch: " + str(key))
                require(sha(s["grc"].encode("utf-8")) == e["source_grc_sha256"], "Source hash mismatch: " + str(key))
                require(e["modern_greek"].strip() and e["requires_philological_review"] is True, "Invalid translation: " + str(key))
                greek[ref] = [{"start":1,"end":1,"text":e["modern_greek"],"status":"TRANSLATED_DRAFT_UNREVIEWED","requires_philological_review":True}]
                bindings[key] = (name, s["label"], e["source_grc_sha256"], d["pass"], item["git_blob"])
                added += 1
            require(len(greek) == before + item["new_el"], "Unexpected coverage change")
            el, en = coverage(ed)
            require(en == w["translationCoverage"]["en"]["translated"], "English coverage changed")
            w["translationCoverage"]["el"]["translated"] = el
            w["fullTranslation"]["el"] = el == w["translationCoverage"]["el"]["total"]
            w["directGreekSections"] = el
            last_pass = d["pass"]
        corrected = apply_editorial_corrections(editions, bindings,
            [load(p) for p in sorted((ROOT / "data/editorial-corrections").glob("*.json")) if not p.name.endswith("-base.json")], index["base_corpus_sha256"])
        require(added == sum(x["new_el"] for x in index["deltas"]), "Total delta count mismatch")
        totals = {l:sum(w["translationCoverage"][l]["translated"] for w in works.values()) for l in ("el","en")}
        ar = sum(w["translationCoverage"]["el"]["translated"] for w in works.values() if w["author"] == "hgw")
        require(totals == {"el":index["effective_counts"]["el"],"en":index["effective_counts"]["en"]} and ar == index["effective_counts"]["aristotle_el"], "Effective count mismatch")
        english = active_rows(z, catalog, index["base_corpus_sha256"])
        new_en = sum(map(len, english.values()))
        for wid, rows in english.items():
            w = works[wid]
            name = "editions/" + w["bundle"] + ".json"
            if name not in editions:
                editions[name] = json.loads(z.read(name))
            merge_views(editions[name], rows)
            w["translationCoverage"]["en"]["translated"] += len(rows)
            w["fullTranslation"]["en"] = w["translationCoverage"]["en"]["translated"] == w["translationCoverage"]["en"]["total"]
            require(coverage(editions[name])[1] == w["translationCoverage"]["en"]["translated"], "English materialization count mismatch")
        totals["en"] += new_en
        english_editions = {"editions/" + works[wid]["bundle"] + ".json": rows for wid, rows in english.items()}
        for name, ed in editions.items():
            original = json.loads(z.read(name))
            expected_views = copy.deepcopy(original)
            if name in english_editions:
                merge_views(expected_views, english_editions[name])
            require(ed["sections"] == original["sections"] and ed.get("views") == expected_views.get("views"), "Original or unrelated views changed")
            require(all(ed["directGreek"]["sections"][k] == v for k,v in original.get("directGreek", {}).get("sections", {}).items()), "Existing Greek changed")
            changes[name] = encode(ed)
        base_docs = [load(p) for p in sorted((ROOT / "data/editorial-corrections").glob("*-base.json"))]
        for doc in base_docs:
            require(doc["format"] == "HELLENIKA base editorial correction v1"
                    and doc["status"] == "AI_REVIEWED_DRAFT"
                    and doc["base_corpus_sha256"] == index["base_corpus_sha256"], "Invalid base editorial correction")
        base_doc = {"format": "HELLENIKA base editorial correction v1", "status": "AI_REVIEWED_DRAFT",
                    "base_corpus_sha256": index["base_corpus_sha256"],
                    "entries": [entry for doc in base_docs for entry in doc["entries"]]}
        base_names = {"editions/" + works[e["work_id"]]["bundle"] + ".json" for e in base_doc["entries"]}
        originals = {name: json.loads(z.read(name)) for name in base_names}
        for name in base_names:
            if name not in editions:
                editions[name] = copy.deepcopy(originals[name])
        prior_coverage = {name: coverage(editions[name]) for name in base_names}
        base_corrected = apply_base_corrections(editions, originals, works, base_doc, index["base_corpus_sha256"])
        for name in base_names:
            require(coverage(editions[name]) == prior_coverage[name] and editions[name]["sections"] == originals[name]["sections"],
                    "Base editorial correction changed coverage or original")
            changes[name] = encode(editions[name])
        # A recovered reading is a separate, source-pinned overlay, never a rewrite of the base archive.
        recovered = set()
        for path in sorted((ROOT / "data/source-recovery").glob("*.json")):
            doc = load(path)
            require(doc["format"] == "HELLENIKA source recovery overlay v1"
                    and doc["status"] == "AI_COLLATED_DRAFT_INDEPENDENT_REVIEW_PENDING"
                    and doc["base_corpus_sha256"] == index["base_corpus_sha256"], "Invalid source recovery")
            for entry in doc["entries"]:
                wid, ref = entry["work_id"], entry["ref"]
                key = (wid, ref)
                require(key not in recovered and wid in works, "Duplicate or unknown source recovery")
                name = "editions/" + works[wid]["bundle"] + ".json"
                require(name in editions, "Recovery requires integrated editions")
                ed = editions[name]
                original = json.loads(z.read(name))
                originals_for_ref = [s for s in original["sections"] if str(s["ref"]) == ref]
                targets = [s for s in ed["sections"] if str(s["ref"]) == ref]
                require(len(originals_for_ref) == len(targets) == 1, "Recovery ref mismatch")
                original_s, target = originals_for_ref[0], targets[0]
                text = original_s["grc"]
                require(original_s["label"] == entry["label"] and text == entry["original_grc"]
                        and sha(text.encode("utf-8")) == entry["source_grc_sha256"]
                        and target["grc"] == text, "Recovery anchor mismatch")
                require(entry["restored_grc"].strip() and entry["restored_grc"] != text
                        and entry["requires_philological_review"] is True
                        and entry["source_url"].startswith("https://")
                        and ref in ed["directGreek"]["sections"] and ref in english.get(wid, {}),
                        "Recovery requires aligned EL and EN drafts")
                prior = coverage(ed)
                target["grc"] = entry["restored_grc"]
                target["source_recovery"] = {"original_grc": text, "source_grc_sha256": entry["source_grc_sha256"],
                    "source_url": entry["source_url"], "editorial_note": entry["editorial_note"],
                    "requires_philological_review": True}
                require(coverage(ed) == prior, "Source recovery changed coverage")
                changes[name] = encode(ed)
                recovered.add(key)
        title_corrected = apply_work_title_corrections(works, bindings, index.get("work_title_corrections", []))
        changes["catalog.json"] = encode(catalog)
        if not verify_only:
            output.parent.mkdir(parents=True, exist_ok=True)
            with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
                staged = Path(tmp) / "corpus.zip"
                with zipfile.ZipFile(staged, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=1) as out:
                    for info in z.infolist():
                        out.writestr(copy.copy(info), changes[info.filename] if info.filename in changes else z.read(info.filename))
                with zipfile.ZipFile(staged) as out:
                    require(out.namelist() == names and out.testzip() is None, "Staged ZIP invalid")
                    for name in names:
                        require(out.read(name) == (changes[name] if name in changes else z.read(name)), "Staged content mismatch: " + name)
                staged.replace(output)
    return {"pass":last_pass,"new_el":added,"new_en":new_en,"editorial_corrections":corrected,"base_editorial_corrections":base_corrected,"work_title_corrections":title_corrected,"effective_counts":totals,"aristotle_el":ar,"output":None if verify_only else str(output),"original_corpus_unchanged":True}

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--corpus", type=Path, default=ROOT / BASE_NAME)
    p.add_argument("--output", type=Path)
    p.add_argument("--verify-only", action="store_true")
    a = p.parse_args()
    require(a.verify_only != bool(a.output), "Choose --verify-only or --output")
    result = stage(a.corpus, a.output, load(ROOT / "data/translation-deltas/index.json"), a.verify_only)
    print(json.dumps(result, ensure_ascii=False, indent=2))

if __name__ == "__main__":
    main()
