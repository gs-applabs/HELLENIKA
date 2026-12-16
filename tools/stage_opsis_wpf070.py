"""Consume the single OPSIS.UI Unified 0.7.0 producer distribution.

Stage only the WPF component used by HELLENIKA. The exact producer source,
unified ZIP SHA-256 and WPF DLL SHA-256 must come from independent producer
evidence. Neither staging nor the returned build arguments approve a release.
"""
import argparse
import hashlib
import io
import json
import os
import re
import zipfile
from pathlib import Path

DLL = "Opsis.UI.Wpf.dll"
DESIGN = {"design/opsis-ui6-tokens.json", "design/opsis-ui6.css",
          "design/opsis-ui6-manifest.json"}
THEMES = {"contrast", "dark", "dawn", "forest", "light", "midnight", "signatureglass"}
DESIGN |= {"design/wpf/opsis-ui6-" + name + ".xaml" for name in THEMES}
BINARIES = {DLL, "Opsis.UI.dll", "Opsis.UI.Composition.dll",
            "Opsis.UI.Composition.Native.dll"}
FILES = BINARIES | DESIGN | {"LICENSE"}
MAX_PACKAGE = 128 * 1024 * 1024
MAX_MEMBER = 64 * 1024 * 1024


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(value):
    return hashlib.sha256(value).hexdigest()


def unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "Duplicate manifest key: " + key)
        result[key] = value
    return result


def decode_manifest(raw):
    result = json.loads(raw.decode("utf-8-sig"), object_pairs_hook=unique_pairs)
    require(isinstance(result, dict), "Invalid manifest")
    return result


def stage(package, destination, source, expected, package_hash):
    require(re.fullmatch(r"[a-f0-9]{40}", source), "Exact producer commit required")
    require(re.fullmatch(r"[a-f0-9]{64}", expected), "Expected WPF DLL SHA-256 required")
    require(re.fullmatch(r"[a-f0-9]{64}", package_hash), "Expected unified ZIP SHA-256 required")
    destination = destination.resolve()
    require(not destination.exists(), "Use a fresh destination; existing files are never replaced")
    require(destination.parent.is_dir(), "Destination parent must exist")

    with package.open("rb") as stream:
        raw = stream.read(MAX_PACKAGE + 1)
    require(0 < len(raw) <= MAX_PACKAGE, "Invalid unified package size")
    require(digest(raw) == package_hash, "Unified ZIP SHA-256 mismatch")
    with zipfile.ZipFile(io.BytesIO(raw)) as archive:
        members = archive.infolist()
        names = FILES | {"manifest.json"}
        require(len(members) == len(names) and {m.filename for m in members} == names,
                "Unexpected or duplicate unified package members")
        require(sum(m.file_size for m in members) <= MAX_PACKAGE, "Unified expanded size exceeded")
        for member in members:
            limit = MAX_MEMBER if member.filename in BINARIES else 2 * 1024 * 1024
            require(not member.is_dir() and not member.flag_bits & 1
                    and 0 < member.file_size <= limit, "Invalid member: " + member.filename)
        payload = {m.filename: archive.read(m) for m in members}

    manifest = decode_manifest(payload["manifest.json"])
    fields = {
        "schema": 1, "source": source, "version": "0.7.0",
        "wpfVersion": "0.7.0", "wpfFileVersion": "0.7.0.0",
        "wpfTargetFramework": "net11.0-windows",
        "wpfAssemblyName": "Opsis.UI.Wpf", "wpfAssemblyVersion": "0.6.1.0",
        "designVersion": "0.7.0", "status": "development-candidate-not-release",
    }
    for key, value in fields.items():
        require(manifest.get(key) == value, "Producer manifest mismatch: " + key)
    hashes = manifest.get("files")
    require(isinstance(hashes, dict) and set(hashes) == FILES, "Incomplete unified manifest")
    for name in FILES:
        require(hashes[name] == digest(payload[name]), "Unified member SHA-256 mismatch: " + name)
    require(hashes[DLL] == expected, "Independently pinned WPF DLL SHA-256 mismatch")
    require(all(payload[name].startswith(b"MZ") for name in BINARIES), "Invalid binary header")
    design = decode_manifest(payload["design/opsis-ui6-manifest.json"])
    require(design.get("schemaVersion") == 1 and design.get("designVersion") == "0.7.0",
            "Wrong shared design version")
    require(design.get("files") == {name: hashes[name] for name in DESIGN - {"design/opsis-ui6-manifest.json"}},
            "Shared design manifest mismatch")

    # One shared distribution, one WPF runtime in the reader, no extra WinForms
    # or Composition copies. Retain the full manifest for provenance.
    selected = {DLL: payload[DLL], "LICENSE": payload["LICENSE"],
                "manifest.json": payload["manifest.json"],
                DLL + ".sha256": (expected + "  " + DLL + "\n").encode("ascii")}
    destination.mkdir()
    written = []
    try:
        for name, value in sorted(selected.items()):
            target = destination / name
            with target.open("xb") as stream:
                written.append(target)
                stream.write(value)
                stream.flush()
                os.fsync(stream.fileno())
        for name, value in selected.items():
            require((destination / name).read_bytes() == value, "Staging readback mismatch: " + name)
    except BaseException:
        for target in written:
            target.unlink(missing_ok=True)
        try:
            destination.rmdir()
        except OSError:
            pass
        raise

    return {
        "source": source, "sha256": expected, "packageSha256": package_hash,
        "package": str(package.resolve()), "dll": str(destination / DLL),
        "version": "0.7.0", "status": "STAGED_CANDIDATE_NOT_RELEASE",
        "candidateBuildProperties": [
            "-p:OpsisWpfDll=" + str(destination / DLL),
            "-p:OpsisWpfExpectedSha256=" + expected,
            "-p:OpsisWpfCertification=true",
        ],
        "requiresExistingGitHubActionsGate": True,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", type=Path, required=True, help="Unified 0.7.0 ZIP")
    parser.add_argument("--destination", type=Path, required=True)
    parser.add_argument("--source", required=True, help="Exact producer commit from independent evidence")
    parser.add_argument("--sha256", required=True, help="Expected WPF DLL SHA-256 from independent evidence")
    parser.add_argument("--package-sha256", required=True, help="Expected unified ZIP SHA-256 from independent evidence")
    args = parser.parse_args()
    print(json.dumps(stage(args.package, args.destination, args.source.lower(), args.sha256.lower(),
                           args.package_sha256.lower()), ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
