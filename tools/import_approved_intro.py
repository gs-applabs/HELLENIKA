"""Import an independently approved original HELLENIKA intro into its existing build contract.

No rendering, transcoding, network access, approval generation or installer execution.
The original file and its reviewed SHA-256 are separate inputs. A package member may
be selected explicitly when the owner supplies the original ZIP and its pinned hash.
"""
import argparse
import hashlib
import io
import json
import os
import re
import zipfile
from pathlib import Path, PurePosixPath

MAX_VIDEO = 256 * 1024 * 1024
MAX_ARCHIVE = 512 * 1024 * 1024
ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Hellenika.Desktop.Wpf" / "Resources"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def read_bounded(path, limit):
    with path.open("rb") as stream:
        data = stream.read(limit + 1)
    require(0 < len(data) <= limit, "Invalid source size")
    return data


def select_video(source, member, archive_hash):
    if member is None:
        require(archive_hash is None, "Archive hash requires an exact member")
        return read_bounded(source, MAX_VIDEO)
    require(archive_hash is not None and re.fullmatch(r"[a-f0-9]{64}", archive_hash),
            "Independent archive SHA-256 required")
    name = PurePosixPath(member)
    require(not name.is_absolute() and ".." not in name.parts and "\\" not in member
            and name.as_posix() == member and name.suffix.lower() == ".mp4",
            "Use the exact original MP4 member path")
    data = read_bounded(source, MAX_ARCHIVE)
    require(sha256(data) == archive_hash, "Original archive SHA-256 mismatch")
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        matches = [item for item in archive.infolist() if item.filename == member]
        require(len(matches) == 1, "Missing or ambiguous original intro member")
        item = matches[0]
        require(not item.is_dir() and not item.flag_bits & 1 and 0 < item.file_size <= MAX_VIDEO,
                "Invalid original intro member")
        return archive.read(item)


def import_intro(source, expected, approval, member=None, archive_hash=None):
    require(re.fullmatch(r"[a-f0-9]{64}", expected), "Reviewed original SHA-256 required")
    require(approval.strip(), "Independent approval/provenance reference required")
    video = select_video(source, member, archive_hash)
    require(sha256(video) == expected, "Original intro SHA-256 mismatch")
    # Minimal ISO base media file admission, not a codec or playback certification.
    require(len(video) >= 16 and video[4:8] == b"ftyp", "Expected original MP4 container")
    require(RESOURCES.is_dir() and not RESOURCES.is_symlink(), "Invalid project resource directory")
    files = {
        RESOURCES / "hellenika-intro.mp4": video,
        RESOURCES / "IntroApproval.sha256": (expected + "\n").encode("ascii"),
    }
    # Never overwrite an existing original or accept a partly installed pair.
    require(all(not path.exists() and not path.is_symlink() for path in files),
            "Existing intro or approval file; reconcile explicitly before import")
    created = []
    try:
        for path, data in files.items():
            with path.open("xb") as stream:
                created.append(path)
                stream.write(data)
                stream.flush()
                os.fsync(stream.fileno())
        for path, data in files.items():
            require(path.read_bytes() == data, "Original import readback mismatch")
    except BaseException:
        for path in reversed(created):
            path.unlink(missing_ok=True)
        raise
    return {"status": "ORIGINAL_IMPORTED_NOT_CERTIFIED", "sha256": expected,
            "source": source.name, "archiveMember": member, "archiveSha256": archive_hash,
            "approvalReference": approval, "paths": [str(p.relative_to(ROOT)) for p in files]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--sha256", required=True, help="Independently reviewed original video SHA-256")
    parser.add_argument("--approval-reference", required=True)
    parser.add_argument("--member", help="Exact MP4 member in original owner ZIP")
    parser.add_argument("--archive-sha256", help="Independent original ZIP SHA-256")
    args = parser.parse_args()
    print(json.dumps(import_intro(args.source, args.sha256.lower(), args.approval_reference,
                                 args.member, args.archive_sha256.lower() if args.archive_sha256 else None),
                     ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
