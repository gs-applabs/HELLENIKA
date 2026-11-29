#!/usr/bin/env python3
"""Prepare/publish one verified HELLENIKA data pack using Git-safe 50 MiB parts."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
MASTER = 'data/translation-master.zip'
MANIFEST = 'data/consolidated-manifest.json'
CHECKPOINT = 'data/translation-checkpoint.json'
PARTS = 'data/offline-parts.json'
PUBLICATION = 'data/unified-publication.json'
AUDITS = ('data/p110-production-audit.json', 'data/p110-archive-audit.json')
PAYLOAD = {'Hellenika.Desktop.Wpf/Data/hellenika-content.zip', 'Hellenika.Desktop.Wpf/Data/Manuscripts-Volume-A.pdf', 'Hellenika.Desktop.Wpf/Resources/Hellenika.ico', 'docs/manuscripts-archive/Manuscripts-Volume-A.pdf', 'docs/manuscripts-archive/Manuscripts-Volume-B.pdf', 'translations/ARISTOTLE_TRANSLATIONS_MASTER.json'}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def digest(p):
    with p.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def write_json(p, d):
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_bytes((json.dumps(d, ensure_ascii=False, indent=2) + '\n').encode('utf-8'))


def extract_checked(z, name, target, expected):
    target.parent.mkdir(parents=True, exist_ok=True)
    with z.open(name) as src, target.open('wb') as dst:
        shutil.copyfileobj(src, dst, 1024 * 1024)
    require(digest(target) == expected, 'SHA256 mismatch: ' + name)


def prepare(pack, dest, expected):
    require(digest(pack) == expected['sha256'], 'Unified pack SHA256 mismatch')
    require(not dest.exists(), 'Preparation directory already exists')
    dest.mkdir(parents=True)
    with zipfile.ZipFile(pack) as z:
        require(len(z.namelist()) == len(set(z.namelist())) and z.testzip() is None, 'Invalid ZIP')
        p = json.loads(z.read(PUBLICATION))
        manifest = json.loads(z.read(MANIFEST))
        require(p['pass'] == expected['pass'] and p['master_sha256'] == expected['master_sha256'], 'Checkpoint mismatch')
        require(manifest == p['production_manifest'] and set(manifest) == PAYLOAD, 'Unexpected production inventory')
        require(manifest['Hellenika.Desktop.Wpf/Data/hellenika-content.zip'] == expected['corpus_sha256'], 'Corpus mismatch')
        extract_checked(z, MASTER, dest / MASTER, p['master_sha256'])
        for name, key in zip(AUDITS, ('production_audit_sha256', 'archive_audit_sha256')):
            extract_checked(z, name, dest / name, p[key])
        # The production ZIP contains only the release data; the MASTER is a separate tracked blob.
        offline = dest / ('HELLENIKA-P%d-offline-data.zip' % p['pass'])
        with zipfile.ZipFile(offline, 'w', compression=zipfile.ZIP_STORED) as out:
            for name, h in manifest.items():
                info = zipfile.ZipInfo(name)
                info.create_system = 0  # Canonical platform marker: identical on Windows and Linux.
                with z.open(name) as src, out.open(info, 'w', force_zip64=True) as dst:
                    sha = hashlib.sha256()
                    while chunk := src.read(1024 * 1024):
                        sha.update(chunk)
                        dst.write(chunk)
                require(sha.hexdigest() == h, 'Production payload mismatch: ' + name)
        with zipfile.ZipFile(offline) as out:
            require(out.testzip() is None and set(out.namelist()) == PAYLOAD, 'Offline ZIP validation failed')
            for name, h in manifest.items():
                with out.open(name) as src:
                    require(hashlib.file_digest(src, 'sha256').hexdigest() == h, 'Offline member mismatch: ' + name)
        parts = []
        with offline.open('rb') as src:
            while chunk := src.read(50 * 1024 * 1024):
                name = offline.name + '.part%02d' % (len(parts) + 1)
                target = dest / name
                target.write_bytes(chunk)
                parts.append({'name': name, 'size': len(chunk), 'sha256': digest(target)})
        joined = hashlib.sha256()
        for part in parts:
            with (dest / part['name']).open('rb') as src:
                while chunk := src.read(1024 * 1024):
                    joined.update(chunk)
        require(joined.hexdigest() == digest(offline), 'Part reconstruction failed')
        write_json(dest / PARTS, {'filename': offline.name, 'size': offline.stat().st_size, 'sha256': digest(offline), 'parts': parts})
        write_json(dest / MANIFEST, manifest)
        write_json(dest / PUBLICATION, p)
        offline.unlink()
    return [MASTER, MANIFEST, PARTS, PUBLICATION, *AUDITS, *(part['name'] for part in parts)]


def git(*args):
    return subprocess.check_output(['git', '-C', str(ROOT), *args], text=True).strip()


def blob_digest(path):
    proc = subprocess.Popen(['git', '-C', str(ROOT), 'show', 'HEAD:' + path], stdout=subprocess.PIPE)
    with proc.stdout as stream:
        result = hashlib.file_digest(stream, 'sha256').hexdigest()
    require(proc.wait() == 0, 'Cannot verify committed blob: ' + path)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('pack', type=Path)
    parser.add_argument('--prepare-only', type=Path, help='Validate and prepare parts, without Git changes')
    parser.add_argument('--push', action='store_true', help='Publish only to a clean, current main')
    args = parser.parse_args()
    require(bool(args.prepare_only) != args.push, 'Use exactly one of --prepare-only or --push')
    checkpoint = json.loads((ROOT / CHECKPOINT).read_text(encoding='utf-8'))
    expected = checkpoint['unified_pack']
    require(expected['pass'] == checkpoint['pass'] and expected['master_sha256'] == checkpoint['master_sha256'], 'Stale publication checkpoint')
    if args.prepare_only:
        print(json.dumps({'prepared': prepare(args.pack, args.prepare_only, expected), 'remote_push_verified': False}, ensure_ascii=False))
        return
    require(git('branch', '--show-current') == 'main', 'Use main')
    require(not git('status', '--porcelain', '--untracked-files=no'), 'Tracked tree must be clean')
    origin = git('remote', 'get-url', 'origin').lower().rstrip('/')
    require(origin.endswith(('/gs-applabs/hellenika', '/gs-applabs/hellenika.git', ':gs-applabs/hellenika.git', ':gs-applabs/hellenika')), 'Wrong origin')
    git('fetch', 'origin', 'main')
    require(git('rev-parse', 'HEAD') == git('rev-parse', 'FETCH_HEAD'), 'Local main is stale')
    with tempfile.TemporaryDirectory(prefix='hellenika-publish-') as tmp:
        dest = Path(tmp) / 'prepared'
        paths = prepare(args.pack, dest, expected)
        if (ROOT / MASTER).exists() and digest(ROOT / MASTER) != expected['master_sha256']:
            from verify_translation_successor import verify_successor
            verify_successor(ROOT / MASTER, dest / MASTER)
        # Do not silently overwrite an untracked or different part from a prior attempt.
        for name in paths:
            if '.part' in name and (ROOT / name).exists():
                require(digest(ROOT / name) == digest(dest / name), 'Conflicting local part: ' + name)
        for name in paths:
            p = ROOT / name
            p.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(dest / name, p)
            require(digest(p) == digest(dest / name), 'Copy failed: ' + name)
        checkpoint['master_status'] = 'TRACKED_IN_GIT'
        checkpoint['runtime_status'] = 'PRODUCTION_DATA_TRACKED_IN_PARTS_NOT_WINDOWS_TESTED'
        checkpoint['tests']['production_corpus'] = 'PASS_STAGED_PRODUCTION_CORPUS'
        checkpoint['unified_pack']['status'] = 'TRACKED_IN_GIT'
        write_json(ROOT / CHECKPOINT, checkpoint)
        paths.append(CHECKPOINT)
        git('add', '--', *paths)
        if git('diff', '--cached', '--name-only'):
            git('commit', '-m', 'Publish verified HELLENIKA translation and production data P%d' % checkpoint['pass'])
        for name in paths:
            require(blob_digest(name) == digest(ROOT / name), 'Committed bytes differ: ' + name)
        commit = git('rev-parse', 'HEAD')
        git('push', 'origin', 'HEAD:refs/heads/main')
        require(git('ls-remote', 'origin', 'refs/heads/main').split()[0] == commit, 'Remote HEAD verification failed')
        git('fetch', 'origin', 'main')
        require(git('rev-parse', 'FETCH_HEAD') == commit, 'Fetch verification failed')
        print(json.dumps({'commit': commit, 'remote_push_verified': True, 'master_sha256': expected['master_sha256'], 'production_corpus_sha256': expected['corpus_sha256'], 'old_archives_deleted': False}, ensure_ascii=False))


if __name__ == '__main__':
    main()
