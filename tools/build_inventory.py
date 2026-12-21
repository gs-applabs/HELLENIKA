#!/usr/bin/env python3
"""Unsigned CI inventory: exact build files and resolved NuGet metadata.
Not a signed release manifest, a licence audit or permission to distribute.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import subprocess
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
SCHEMA = "HELLENIKA CI build inventory v1"

def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()

def safe_files(root):
    root = root.absolute()
    def check(path):
        st = path.lstat()
        if path.is_symlink() or getattr(st, "st_file_attributes", 0) & 0x400:
            raise ValueError(f"Redirected payload path: {path}")
        return st
    for part in reversed((root, *root.parents)):
        check(part)
    for folder, dirs, files in os.walk(root, followlinks=False):
        for name in sorted(dirs):
            check(Path(folder) / name)
        for name in sorted(files):
            path = Path(folder) / name
            if not stat.S_ISREG(check(path).st_mode):
                raise ValueError(f"Not a regular file: {path}")
            yield path

def inventory(payload, assets, pin, commit):
    if not re.fullmatch(r"[a-f0-9]{40}", commit):
        raise ValueError("Invalid source commit")
    source = ET.parse(pin).getroot()
    pinned_hash = source.findtext("./PropertyGroup/OpsisWpfPinnedSha256")
    pinned_version = source.findtext("./PropertyGroup/OpsisWpfPinnedFileVersion")
    if not pinned_hash or not re.fullmatch(r"[0-9a-fA-F]{64}", pinned_hash) or not pinned_version:
        raise ValueError("Incomplete WPF pin")
    files = []
    for path in safe_files(payload):
        name = path.relative_to(payload.absolute()).as_posix()
        files.append({"path": name, "bytes": path.stat().st_size, "sha256": sha256(path)})
    files.sort(key=lambda row: row["path"])
    names = {row["path"].casefold() for row in files}
    if not files or len(names) != len(files):
        raise ValueError("Empty inventory or case-insensitive duplicate")
    wpf = next((row for row in files if row["path"] == "Opsis.UI.Wpf.dll"), None)
    if wpf is None or wpf["sha256"] != pinned_hash.lower():
        raise ValueError("Published WPF DLL differs from pinned SHA-256")
    if "hellenika-ci-overlay-test.exe" not in names:
        raise ValueError("Expected fixture executable")
    doc = json.loads(assets.read_text(encoding="utf-8-sig"))
    packages = []
    for name, row in sorted(doc["libraries"].items()):
        if row.get("type") != "package":
            continue
        package, version = name.rsplit("/", 1)
        packages.append({"id": package, "version": version,
                         "nugetSha512": row.get("sha512"),
                         "scope": "resolved restore metadata, not proof of deployed component"})
    return {
        "schema": SCHEMA, "scope": "SYNTHETIC CI FIXTURE — NOT PRODUCTION",
        "sourceCommit": commit, "signature": "UNSIGNED",
        "releaseAuthorization": False, "licenseReview": "NOT_PERFORMED",
        "runtime": "win-x64",
        "wpf": {"fileVersionPin": pinned_version, "sha256": wpf["sha256"],
                "source": source.findtext("./PropertyGroup/OpsisWpfPinnedSource"),
                "deliveryCommit": source.findtext("./PropertyGroup/OpsisWpfPinnedDeliveryCommit")},
        "fileCount": len(files), "files": files,
        "resolvedPackageCount": len(packages), "resolvedNuGetPackages": packages
    }

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--payload", type=Path, required=True)
    parser.add_argument("--assets", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    payload = args.payload.absolute()
    output = args.output.resolve()
    if output.is_relative_to(payload.resolve()):
        parser.error("Inventory output must be outside the hashed payload")
    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    if os.environ.get("GITHUB_SHA") and os.environ["GITHUB_SHA"] != commit:
        raise ValueError("CI commit differs from checkout")
    data = inventory(payload, args.assets, ROOT / "Hellenika.Desktop.Wpf/OpsisWpfPin.props", commit)
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=output.parent, delete=False) as handle:
        temp = Path(handle.name)
        try:
            json.dump(data, handle, ensure_ascii=False, indent=2)
            handle.write("\n")
        except BaseException:
            handle.close()
            temp.unlink(missing_ok=True)
            raise
    try:
        os.replace(temp, output)
    finally:
        temp.unlink(missing_ok=True)
    print(f"UNSIGNED FIXTURE: {data['fileCount']} hashed files, {data['resolvedPackageCount']} resolved packages")
if __name__ == "__main__":
    main()
