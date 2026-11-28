#!/usr/bin/env python3
"""Reject translation history regressions before replacing the canonical MASTER."""
import argparse
import hashlib
import json
from pathlib import Path
import zipfile

F = 'translation-manifest.json'
I = 'translation-index.json'
M = 'translations/ARISTOTLE_TRANSLATIONS_MASTER.json'


def require(ok, message):
    if not ok:
        raise ValueError(message)


def read(z, name):
    return json.loads(z.read(name))


def digest(raw):
    return hashlib.sha256(raw).hexdigest()


def refmap(rows, key):
    result = {key(x): x for x in rows}
    require(len(result) == len(rows), 'Duplicate record')
    return result


def subset(old, new, label):
    for key, value in old.items():
        require(key in new and new[key] == value, 'Lost or altered record: ' + label + ':' + str(key))


def manifest(z):
    require(len(z.namelist()) == len(set(z.namelist())), 'Duplicate ZIP member')
    f = read(z, F)
    require(digest(z.read(M)) == f['master_sha256'], 'Aristotle master hash mismatch')
    hashes = f['translation_files_sha256']
    require(set(hashes) == {n for n in z.namelist() if n.startswith('editions/') and n.endswith('.json')}, 'Edition inventory mismatch')
    return f


def verify_successor(previous, candidate):
    with zipfile.ZipFile(previous) as old, zipfile.ZipFile(candidate) as new:
        a, b = manifest(old), manifest(new)
        require(a['source_corpus_sha256'] == b['source_corpus_sha256'], 'Different original corpus')
        require(a['last_consolidated_pass']['number'] <= b['last_consolidated_pass']['number'], 'Pass regression')
        ai, bi = read(old, I)['works'], read(new, I)['works']
        require(set(ai) == set(bi), 'Work inventory changed')
        for wid, w in ai.items():
            v = bi[wid]
            require((w['bundle'], w['author']) == (v['bundle'], v['author']), 'Work identity changed: ' + wid)
            for lang in ('el', 'en'):
                x, y = w['translationCoverage'][lang], v['translationCoverage'][lang]
                require(x['total'] == y['total'] and x['translated'] <= y['translated'], 'Coverage regression: ' + wid + ':' + lang)
        ak, bk = a['translation_files_sha256'], b['translation_files_sha256']
        require(set(ak) <= set(bk), 'Edition lost')
        changed = 0
        for name, h in bk.items():
            raw = new.read(name)
            require(digest(raw) == h, 'Candidate edition hash mismatch: ' + name)
            if name not in ak:
                continue
            prior = old.read(name)
            require(digest(prior) == ak[name], 'Previous edition hash mismatch: ' + name)
            if h == ak[name]:
                continue
            changed += 1
            x, y = json.loads(prior), json.loads(raw)
            key = lambda row: str(row['ref'])
            subset(refmap(x.get('sections', []), key), refmap(y.get('sections', []), key), name + '/sections')
            subset(x.get('directGreek', {}).get('sections', {}), y.get('directGreek', {}).get('sections', {}), name + '/directGreek')
            for lang, rows in x.get('views', {}).items():
                subset(refmap(rows, key), refmap(y.get('views', {}).get(lang, []), key), name + '/views/' + lang)
            for field in ('translations', 'reviewed', 'edited', 'editedSample', 'source_language_by_ref', 'legacyRefs', 'editorialNote', 'original'):
                if field in x:
                    require(x[field] == y.get(field), 'Changed edition metadata: ' + name + '/' + field)
        key = lambda e: (e['work_id'], str(e['ref']))
        am, bm = refmap(read(old, M)['entries'], key), refmap(read(new, M)['entries'], key)
        subset(am, bm, 'Aristotle MASTER')
        return {'previous_editions': len(ak), 'candidate_editions': len(bk), 'changed_editions': changed, 'previous_entries': len(am), 'candidate_entries': len(bm), 'lost_or_changed_records': 0}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('previous', type=Path)
    p.add_argument('candidate', type=Path)
    a = p.parse_args()
    try:
        print(json.dumps(verify_successor(a.previous, a.candidate), ensure_ascii=False))
    except (ValueError, KeyError, OSError, zipfile.BadZipFile) as exc:
        p.exit(1, str(exc) + '\n')


if __name__ == '__main__':
    main()
