#!/usr/bin/env python3
"""Publish one verified translation MASTER using the existing strict importer.
Run from a clean HELLENIKA clone with Git credentials. Never force-push.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile
from import_translation_master import validate, import_corpus
from verify_translation_successor import verify_successor

ROOT = Path(__file__).resolve().parents[1]
TARGET = ROOT / "data/translation-master.zip"
CHECKPOINT = ROOT / "data/translation-checkpoint.json"


def git(*args):
    return subprocess.check_output(["git", "-C", str(ROOT), *args], text=True).strip()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("master", type=Path)
    parser.add_argument("--push", action="store_true", help="Push main to origin without force")
    parser.add_argument("--corpus", type=Path, help="Optional complete source corpus")
    parser.add_argument("--output", type=Path, help="Separate staged corpus output")
    parser.add_argument("--allow-rebase", action="store_true")
    args = parser.parse_args()
    require(bool(args.corpus) == bool(args.output), "--corpus and --output must be paired")
    require(git("branch", "--show-current") == "main", "Use the main branch")
    require(not git("status", "--porcelain", "--untracked-files=no"), "Tracked working tree must be clean")
    origin = git("remote", "get-url", "origin").lower().rstrip("/")
    require(origin.endswith(("/gs-applabs/hellenika", "/gs-applabs/hellenika.git", ":gs-applabs/hellenika.git", ":gs-applabs/hellenika")), "Wrong origin")
    if args.push:
        git("fetch", "origin", "main")
        require(git("rev-parse", "HEAD") == git("rev-parse", "FETCH_HEAD"), "Local main is not the latest remote main")
    d = json.loads(CHECKPOINT.read_text(encoding="utf-8"))
    h = digest(args.master)
    require(h == d["master_sha256"], "MASTER differs from latest checkpoint")
    with zipfile.ZipFile(args.master) as z:
        f, i, editions, counts = validate(z)
    require(f["last_consolidated_pass"]["number"] == d["pass"], "Pass mismatch")
    require(all(counts[l] == d["counts"][l] for l in ("el", "en")), "Coverage mismatch")
    replace = not TARGET.exists() or digest(TARGET) != h
    if TARGET.exists() and replace:
        print(json.dumps({"history_verification": verify_successor(TARGET, args.master)}, ensure_ascii=False))
    if args.corpus:
        result = import_corpus(args.master, args.corpus, args.output, args.allow_rebase)
        print(json.dumps(result, ensure_ascii=False))
    if replace:
        temp = TARGET.with_suffix(".zip.tmp")
        require(not temp.exists(), "Temporary file exists")
        try:
            shutil.copyfile(args.master, temp)
            require(digest(temp) == h, "Copy verification failed")
            temp.replace(TARGET)
        finally:
            if temp.exists():
                temp.unlink()
    d["master_status"] = "TRACKED_IN_GIT"
    d["runtime_status"] = "NOT_IMPORTED"
    d["tests"]["full_master_validation"] = "PASS_LOCAL_P" + str(d["pass"])
    if args.corpus:
        d["tests"]["production_corpus"] = "STAGED_IMPORT_PASS_NOT_DEPLOYED"
    CHECKPOINT.write_text(json.dumps(d, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    git("add", "--", str(TARGET), str(CHECKPOINT))
    if git("diff", "--cached", "--name-only"):
        git("commit", "-m", "Track verified complete translation MASTER P" + str(d["pass"]))
    require(git("ls-files", "--", "data/translation-master.zip") == "data/translation-master.zip", "MASTER not tracked")
    # Verify the committed bytes against the exact ZIP, not the checkpoint alone.
    blob = subprocess.check_output(["git", "-C", str(ROOT), "show", "HEAD:data/translation-master.zip"])
    require(hashlib.sha256(blob).hexdigest() == h, "Committed MASTER hash mismatch")
    commit = git("rev-parse", "HEAD")
    if args.push:
        git("push", "origin", "HEAD:refs/heads/main")
        require(git("ls-remote", "origin", "refs/heads/main").split()[0] == commit, "Remote HEAD verification failed")
    print(json.dumps({"commit": commit, "master_sha256": h, "coverage": counts, "remote_push_verified": args.push, "runtime_deployed": False}, ensure_ascii=False))


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError, subprocess.CalledProcessError, zipfile.BadZipFile) as exc:
        sys.exit(str(exc))
