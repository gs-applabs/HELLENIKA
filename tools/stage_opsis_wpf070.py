"""Stage the canonical OPSIS.UI WPF 0.7.0 producer package for the reader.

This is a distribution consumer, not a release or certification command.
The exact source SHA and DLL SHA-256 must come from the approved producer
evidence, independently of the ZIP. Existing production pins are untouched.
"""
import argparse
import hashlib
import json
import os
import re
import zipfile
from pathlib import Path

DLL = "Opsis.UI.Wpf.dll"
FILES = {"LICENSE", DLL, DLL + ".sha256", "manifest.json"}
LIMITS = {"LICENSE": 128 * 1024, DLL: 64 * 1024 * 1024,
          DLL + ".sha256": 1024, "manifest.json": 64 * 1024}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "Duplicate manifest key: " + key)
        result[key] = value
    return result


def stage(package, destination, source, expected):
    require(re.fullmatch(r"[a-f0-9]{40}", source), "Exact producer commit required")
    require(re.fullmatch(r"[a-f0-9]{64}", expected), "Expected producer DLL SHA-256 required")
    destination = destination.resolve()
    require(not destination.exists(), "Use a fresh destination; existing files are never replaced")
    require(destination.parent.is_dir(), "Destination parent must exist")

    with zipfile.ZipFile(package) as archive:
        members = archive.infolist()
        require(len(members) == len(FILES) and {m.filename for m in members} == FILES,
                "Unexpected or duplicate package members")
        for member in members:
            require(not member.is_dir() and not member.flag_bits & 1
                    and 0 < member.file_size <= LIMITS[member.filename],
                    "Invalid member: " + member.filename)
        payload = {m.filename: archive.read(m) for m in members}
    manifest = json.loads(payload["manifest.json"].decode("utf-8-sig"), object_pairs_hook=unique_pairs)
    require(isinstance(manifest, dict), "Invalid producer manifest")
    fields = {
        "schema": 1, "source": source, "version": "0.7.0",
        "fileVersion": "0.7.0.0", "targetFramework": "net11.0-windows",
        "assemblyName": "Opsis.UI.Wpf", "assemblyVersion": "0.6.1.0",
        "sha256": expected,
    }
    for key, value in fields.items():
        require(manifest.get(key) == value, "Producer manifest mismatch: " + key)
    require(manifest.get("status") == "development-candidate-not-release",
            "Unexpected producer package status")
    require(payload[DLL].startswith(b"MZ"), "Not a Windows binary")
    require(hashlib.sha256(payload[DLL]).hexdigest() == expected, "DLL SHA-256 mismatch")
    require(payload[DLL + ".sha256"].decode("ascii").split() == [expected, DLL],
            "Producer digest sidecar mismatch")

    # Publish only a new directory, without overwriting existing approved inputs.
    # mkdir is exclusive; partial outputs are removed only if created by this invocation.
    destination.mkdir()
    written = []
    try:
        for name, value in sorted(payload.items()):
            target = destination / name
            with target.open("xb") as stream:
                written.append(target)
                stream.write(value)
                stream.flush()
                os.fsync(stream.fileno())
        for name, value in payload.items():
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
        "source": source,
        "sha256": expected,
        "package": str(package.resolve()),
        "dll": str(destination / DLL),
        "version": "0.7.0",
        "status": "STAGED_CANDIDATE_NOT_RELEASE",
        "candidateBuildProperties": [
            "-p:OpsisWpfDll=" + str(destination / DLL),
            "-p:OpsisWpfExpectedSha256=" + expected,
            "-p:OpsisWpfCertification=true",
        ],
        "requiresExistingGitHubActionsGate": True,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", type=Path, required=True)
    parser.add_argument("--destination", type=Path, required=True)
    parser.add_argument("--source", required=True, help="Producer commit SHA from independent evidence")
    parser.add_argument("--sha256", required=True, help="Expected DLL SHA-256 from independent evidence")
    args = parser.parse_args()
    print(json.dumps(stage(args.package, args.destination, args.source.lower(), args.sha256.lower()),
                     ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
