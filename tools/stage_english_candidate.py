#!/usr/bin/env python3
"""Stage a reviewed English candidate into a separate copy of the canonical ZIP.
Never replace the live corpus or change the Greek delta index.
"""
import argparse
import copy
import hashlib
import json
import os
from pathlib import Path
import tempfile
import zipfile
from english_overlay import entry_attribution

ROOT = Path(__file__).resolve().parents[1]


def require(ok, message):
    if not ok:
        raise ValueError(message)


def encode(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def stage(corpus, pack, output=None):
    require(pack["format"] == "HELLENIKA English integration candidate v1" and
            pack["status"] == "AI_REVIEWED_DRAFT_NOT_RUNTIME_ACTIVATED", "Invalid candidate")
    require(digest(corpus) == pack["base_corpus_sha256"], "Wrong binary corpus base")
    require(output is None or (output.resolve() != corpus.resolve() and not output.exists()), "Refusing to overwrite")
    changes = {}
    added = 0
    with zipfile.ZipFile(corpus) as z:
        names = z.namelist()
        require(len(names) == len(set(names)) and z.testzip() is None, "Invalid source ZIP")
        catalog = json.loads(z.read("catalog.json"))
        works = {w["id"]: w for w in catalog["works"]}
        require(len(works) == len(catalog["works"]), "Duplicate catalog ID")
        seen = set()
        for candidate in pack["works"]:
            wid = candidate["work_id"]
            require(wid in works and wid not in seen, "Unknown or duplicate work: " + wid)
            seen.add(wid)
            w = works[wid]
            require(w["bundle"] == candidate["bundle"], "Bundle mismatch")
            name = "editions/" + w["bundle"] + ".json"
            require(name not in changes, "Duplicate edition")
            ed = json.loads(z.read(name))
            source = {str(s["ref"]): s for s in ed["sections"]}
            cover = w["translationCoverage"]["en"]
            require(len(source) == len(ed["sections"]) == candidate["expected_total"] == cover["total"], "Source count mismatch")
            views = ed.setdefault("views", {})
            english = views.setdefault("en", [])
            require(isinstance(english, list), "Invalid English view")
            existing_refs = [str(s["ref"]) for s in english]
            require(len(existing_refs) == len(set(existing_refs)), "Duplicate base English view")
            existing = {str(s["ref"]) for s in english + ed["sections"] if s.get("en", "").strip()}
            require(existing <= source.keys() and len(existing) == cover["translated"] == candidate["expected_base_en"], "Base English coverage mismatch")
            pending = set()
            for e in candidate["entries"]:
                ref = e["ref"]
                require(ref in source and ref not in pending and ref not in existing and ref not in existing_refs, "Existing or duplicate English ref: " + ref)
                original = source[ref]
                require(original["label"] == e["label"] and hashlib.sha256(original["grc"].encode("utf-8")).hexdigest() == e["source_grc_sha256"], "Source mismatch: " + ref)
                require(e["source_language"] in {"grc", "la"} and e["english"].strip() and e["requires_philological_review"] is True and e["publication_ready"] is False, "Invalid draft")
                english.append({"ref": ref, "en": e["english"], **entry_attribution(e, pack["pass"]), "requires_philological_review": True, "editorial_note": e["editorial_note"]})
                pending.add(ref)
            require(len(existing | pending) <= cover["total"], "English coverage overflow")
            cover["translated"] = len(existing | pending)
            w["fullTranslation"]["en"] = cover["translated"] == cover["total"]
            changes[name] = encode(ed)
            added += len(pending)
        require(added == pack["expected_new_en"] and added > 0, "Candidate total mismatch")
        changes["catalog.json"] = encode(catalog)
        if output is not None:
            output.parent.mkdir(parents=True, exist_ok=True)
            with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
                staged = Path(tmp) / "candidate.zip"
                with zipfile.ZipFile(staged, "w", compression=zipfile.ZIP_DEFLATED) as out:
                    for info in z.infolist():
                        out.writestr(copy.copy(info), changes[info.filename] if info.filename in changes else z.read(info.filename))
                with zipfile.ZipFile(staged) as out:
                    require(out.namelist() == names and out.testzip() is None, "Invalid staged ZIP")
                    for name in names:
                        require(out.read(name) == (changes[name] if name in changes else z.read(name)), "Staged member mismatch: " + name)
                os.link(staged, output)  # Atomic no-overwrite publication on the same filesystem.
    return {"new_en": added, "works": len(seen), "output": str(output) if output else None, "status": "STAGED_DRAFT_NOT_RUNTIME_CERTIFIED"}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--corpus", type=Path, default=ROOT / "Hellenika.Desktop.Wpf/Data/hellenika-content.zip")
    p.add_argument("--candidate", type=Path, required=True)
    p.add_argument("--output", type=Path)
    p.add_argument("--verify-only", action="store_true")
    a = p.parse_args()
    require(a.verify_only != bool(a.output), "Choose --verify-only or --output")
    print(json.dumps(stage(a.corpus, json.loads(a.candidate.read_text(encoding="utf-8")), a.output), indent=2))


if __name__ == "__main__":
    main()
