"""Validate explicitly activated English drafts against the immutable corpus."""
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "data/english-overlays/index.json"
PACKS = ROOT / "data/english-integration-candidates"


def require(ok, message):
    if not ok:
        raise ValueError("English overlay: " + message)


def git_blob(raw):
    return hashlib.sha1(b"blob " + str(len(raw)).encode() + b"\0" + raw).hexdigest()


def validate_pack(archive, works, pack, base_hash, seen):
    require(pack["format"] == "HELLENIKA English integration candidate v1"
            and pack["status"] == "AI_REVIEWED_DRAFT_NOT_RUNTIME_ACTIVATED"
            and pack["base_corpus_sha256"] == base_hash, "wrong package base/status")
    result = {}
    local = set()
    for candidate in pack["works"]:
        wid = candidate["work_id"]
        require(wid in works and wid not in local and wid not in seen, "duplicate/unknown work: " + wid)
        local.add(wid)
        work = works[wid]
        require(candidate["bundle"] == work["bundle"], "bundle mismatch")
        ed = json.loads(archive.read("editions/" + work["bundle"] + ".json"))
        source = {str(s["ref"]): s for s in ed["sections"]}
        cov = work["translationCoverage"]["en"]
        require(len(source) == len(ed["sections"]) == candidate["expected_total"] == cov["total"], "source count mismatch")
        views = ed.get("views", {}).get("en", [])
        view_refs = [str(s["ref"]) for s in views]
        require(len(view_refs) == len(set(view_refs)) and set(view_refs) <= source.keys(), "invalid base view")
        existing = {str(s["ref"]) for s in views + ed["sections"] if (s.get("en") or "").strip()}
        require(len(existing) == cov["translated"] == candidate["expected_base_en"], "base English coverage mismatch")
        rows = {}
        for e in candidate["entries"]:
            ref = e["ref"]
            require(ref in source and ref not in rows and ref not in existing, "duplicate/existing English ref: " + ref)
            original = source[ref]
            require(original["label"] == e["label"] and hashlib.sha256(original["grc"].encode("utf-8")).hexdigest() == e["source_grc_sha256"], "source mismatch: " + ref)
            require(e["source_language"] in ("grc", "la") and e["english"].strip()
                    and e["requires_philological_review"] is True and e["publication_ready"] is False, "invalid draft")
            rows[ref] = {"ref": ref, "en": e["english"], "source": "HELLENIKA direct source translation " + pack["pass"],
                         "status": "AI_REVIEWED_DRAFT", "requires_philological_review": True,
                         "editorial_note": e["editorial_note"]}
        require(rows and len(existing) + len(rows) <= cov["total"], "coverage overflow")
        result[wid] = rows
    require(sum(map(len, result.values())) == pack["expected_new_en"], "package total mismatch")
    return result


def active_rows(archive, catalog, base_hash, index_path=INDEX, packs_dir=PACKS):
    index = json.loads(index_path.read_bytes())
    require(index["format"] == "HELLENIKA active English overlay index v1" and
            index["status"] == "ACTIVE_DRAFTS_INDEPENDENT_REVIEW_PENDING" and
            index["base_corpus_sha256"] == base_hash, "wrong index base/status")
    works = {w["id"]: w for w in catalog["works"]}
    require(len(works) == len(catalog["works"]), "duplicate catalog work")
    result = {}
    for item in index["packages"]:
        name = item["file"]
        require(Path(name).name == name and name.endswith(".json"), "invalid package name")
        raw = (packs_dir / name).read_bytes()
        require(git_blob(raw) == item["git_blob"], "package blob mismatch")
        rows = validate_pack(archive, works, json.loads(raw), base_hash, result)
        require(sum(map(len, rows.values())) == item["new_en"], "index package count mismatch")
        result.update(rows)
    require(sum(map(len, result.values())) == index["expected_new_en"], "index total mismatch")
    return result


def merge_views(edition, rows):
    """Replace only blank English placeholders, preserve all other fields."""
    views = edition.setdefault("views", {}).setdefault("en", [])
    positions = {str(row["ref"]): i for i, row in enumerate(views)}
    for ref, row in rows.items():
        if ref in positions:
            pos = positions[ref]
            require(not (views[pos].get("en") or "").strip(), "existing English changed")
            views[pos] = {**views[pos], **row}
        else:
            views.append(dict(row))
