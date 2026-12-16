#!/usr/bin/env python3
"""Validate the translation MASTER and merge into a separate offline corpus (never in-place)."""
import argparse
import copy
import hashlib
import json
import os
import tempfile
from pathlib import Path
import zipfile

M = 'translations/ARISTOTLE_TRANSLATIONS_MASTER.json'
I = 'translation-index.json'
F = 'translation-manifest.json'


def require(ok, message):
    if not ok:
        raise ValueError(message)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def encode(data):
    return (json.dumps(data, ensure_ascii=False, indent=2) + '\n').encode('utf-8')


def checked_zip(z):
    require(len(z.namelist()) == len(set(z.namelist())), 'Duplicate ZIP member')
    require(z.testzip() is None, 'ZIP CRC failure')


def refs(rows):
    result = {str(r['ref']): r for r in rows}
    require(len(result) == len(rows), 'Duplicate ref')
    return result


def coverage(d):
    el = d.get('directGreek', {}).get('sections', {})
    en = {r for r, s in refs(d.get('views', {}).get('en', [])).items() if s.get('en')}
    en |= {r for r, s in refs(d.get('sections', [])).items() if s.get('en')}
    require(all(any(x.get('text', '').strip() for x in rows) for rows in el.values()), 'Empty EL translation')
    return {'el': len(el), 'en': len(en)}


def validate(z):
    checked_zip(z)
    f, i, m = [json.loads(z.read(n)) for n in (F, I, M)]
    require(sha(z.read(M)) == f['master_sha256'], 'Aristotle MASTER hash mismatch')
    hashes = f['translation_files_sha256']
    require(set(hashes) == {n for n in z.namelist() if n.startswith('editions/') and n.endswith('.json')}, 'Edition inventory mismatch')
    editions = {}
    for n, h in hashes.items():
        raw = z.read(n)
        require(sha(raw) == h, 'Edition hash mismatch: ' + n)
        d = json.loads(raw)
        source = refs(d['sections'])
        require(all('source_grc_sha256' in s and 'grc' not in s for s in source.values()), 'Missing hash or unexpected original: ' + n)
        for r in d.get('directGreek', {}).get('sections', {}):
            require(r in source, 'Unmatched Greek ref: ' + n + ':' + r)
        for lang, rows in d.get('views', {}).items():
            missing = set(refs(rows)) - source.keys()
            # A legacy whole-work rendition has no section alignment; preserve it but never count it as a ref.
            require(not missing or (n == 'editions/tlg0059.tlg002.json' and lang == 'el' and missing == {'1'} and refs(rows)['1'].get('label') == 'Ολόκληρο έργο'), 'Unmatched view ref: ' + n + ':' + lang)
        editions[n] = d
    counts = {'el': 0, 'en': 0}
    aristotle = counts.copy()
    for w in i['works'].values():
        n = 'editions/' + w['bundle'] + '.json'
        c = coverage(editions.get(n, {}))
        for lang, count in c.items():
            require(count == w['translationCoverage'][lang]['translated'], 'Coverage mismatch: ' + n + ':' + lang)
            counts[lang] += count
            if w['author'] == 'hgw':
                aristotle[lang] += count
    for lang in counts:
        require(counts[lang] == f['coverage_from_catalog'][lang + '_translated'], 'Catalog coverage mismatch')
        require(aristotle[lang] == f['aristotle'][lang], 'Aristotle coverage mismatch')
    require(len(m['entries']) == f['aristotle']['master_entries'], 'Aristotle entry count mismatch')
    require(len({(e['work_id'], e['ref']) for e in m['entries']}) == len(m['entries']), 'Duplicate Aristotle MASTER entry')
    for e in m['entries']:
        d = editions[e['edition_file']]
        ref = e['ref']
        require(ref in d['directGreek']['sections'], 'Missing Aristotle EL: ' + ref)
        source_hash = refs(d['sections'])[ref]['source_grc_sha256']
        require(e.get('source_grc_sha256', source_hash) == source_hash, 'Aristotle source hash mismatch: ' + ref)
        require(e['modern_greek'] == '\n\n'.join(x['text'] for x in d['directGreek']['sections'][ref]), 'Aristotle text mismatch: ' + ref)
    return f, i, editions, counts


def merge(a, b, path):
    """Union only. Conflicting existing values require explicit editorial reconciliation."""
    if a == b:
        return copy.deepcopy(a)
    if isinstance(a, dict) and isinstance(b, dict):
        result = copy.deepcopy(a)
        for k, v in b.items():
            result[k] = merge(result[k], v, path + '/' + k) if k in result else copy.deepcopy(v)
        return result
    if isinstance(a, list) and isinstance(b, list):
        if all(isinstance(x, dict) and 'ref' in x for x in a + b):
            x, y = refs(a), refs(b)
            return list(merge(x, y, path).values())
        if all(isinstance(x, dict) and {'start', 'end'} <= x.keys() for x in a + b):
            def blocks(rows):
                d = {(x['start'], x['end']): x for x in rows}
                require(len(d) == len(rows), 'Duplicate block: ' + path)
                return d
            x, y = blocks(a), blocks(b)
            for k, v in y.items():
                x[k] = merge(x[k], v, path + '/' + str(k)) if k in x else copy.deepcopy(v)
            return list(x.values())
        if not a:
            return copy.deepcopy(b)
        if not b:
            return copy.deepcopy(a)
    if a is None or a == '':
        return copy.deepcopy(b)
    if b is None or b == '':
        return copy.deepcopy(a)
    raise ValueError('Conflict (no overwrite): ' + path)


def merge_edition(base, patch, name):
    original = refs(base['sections'])
    updates = refs(patch['sections'])
    for r, p in updates.items():
        require(r in original, 'Missing source ref: ' + name + ':' + r)
        require(sha(original[r]['grc'].encode('utf-8')) == p['source_grc_sha256'], 'Source hash mismatch: ' + name + ':' + r)
    # Keep every ancient section, in the original sequence. Patch sections are sparse.
    sections = [merge(s, updates[str(s['ref'])], name + '/sections/' + str(s['ref'])) if str(s['ref']) in updates else copy.deepcopy(s) for s in base['sections']]
    result = merge({k: v for k, v in base.items() if k != 'sections'}, {k: v for k, v in patch.items() if k != 'sections'}, name)
    result['sections'] = sections
    require([(s['ref'], s['grc']) for s in sections] == [(s['ref'], s['grc']) for s in base['sections']], 'Original text changed: ' + name)
    return result


def import_corpus(master, corpus, output, allow_rebase=False):
    require(master.resolve() != output.resolve() and corpus.resolve() != output.resolve(), 'Output must be separate')
    require(not output.exists(), 'Refusing to overwrite output')
    with zipfile.ZipFile(master) as mz, zipfile.ZipFile(corpus) as cz:
        f, i, editions, counts = validate(mz)
        checked_zip(cz)
        with corpus.open('rb') as stream:
            actual = hashlib.file_digest(stream, 'sha256').hexdigest()
        require(actual == f['source_corpus_sha256'] or allow_rebase, 'Source corpus hash differs; use the exact source or --allow-rebase for strict per-ref checks')
        catalog = json.loads(cz.read('catalog.json'))
        works = {w['id']: w for w in catalog['works']}
        require(len(works) == len(catalog['works']) and set(works) == set(i['works']), 'Catalog work inventory mismatch')
        replacements = {}
        errors = []
        for wid, meta in i['works'].items():
            w = works[wid]
            require(w['bundle'] == meta['bundle'] and w['author'] == meta['author'], 'Catalog identity mismatch: ' + wid)
            n = 'editions/' + meta['bundle'] + '.json'
            if n not in editions:
                continue
            try:
                d = merge_edition(json.loads(cz.read(n)), editions[n], n)
                c = coverage(d)
                for lang, count in c.items():
                    total = len(d['sections'])
                    require(count >= meta['translationCoverage'][lang]['translated'], 'Coverage loss: ' + n)
                    w.setdefault('translationCoverage', {})[lang] = {'translated': count, 'total': total}
                    w.setdefault('fullTranslation', {})[lang] = count == total
                w['directGreekSections'] = c['el']
                replacements[n] = encode(d)
            except (ValueError, KeyError) as e:
                errors.append(str(e))
        require(not errors, 'Import blocked; originals unchanged:\n' + '\n'.join(errors))
        replacements['catalog.json'] = encode(catalog)
        # Stage on the destination filesystem, with a private temporary directory.
        # A concurrent importer must never replace a candidate published by another process.
        output.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(prefix='.hellenika-import-', dir=output.parent) as directory:
            temp = Path(directory) / 'candidate.zip'
            with zipfile.ZipFile(temp, 'w', compression=zipfile.ZIP_DEFLATED) as nz:
                for info in cz.infolist():
                    nz.writestr(copy.copy(info), replacements[info.filename] if info.filename in replacements else cz.read(info.filename))
            with zipfile.ZipFile(temp) as nz:
                checked_zip(nz)
                require(nz.namelist() == cz.namelist(), 'Corpus inventory changed')
                for name in cz.namelist():
                    expected = replacements[name] if name in replacements else cz.read(name)
                    require(nz.read(name) == expected, 'Staged member mismatch: ' + name)
            with temp.open('r+b') as stream:
                os.fsync(stream.fileno())
            # Hard-link admission is atomic and refuses an existing destination.
            # Unsupported filesystems fail closed; never fall back to replace().
            os.link(temp, output)
    return {'editions_merged': len(replacements) - 1, 'master_coverage': counts, 'output': str(output)}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('master', type=Path)
    p.add_argument('--corpus', type=Path)
    p.add_argument('--output', type=Path)
    p.add_argument('--allow-rebase', action='store_true')
    a = p.parse_args()
    if bool(a.corpus) != bool(a.output):
        p.error('--corpus and --output must be used together')
    try:
        if a.corpus:
            result = import_corpus(a.master, a.corpus, a.output, a.allow_rebase)
        else:
            with zipfile.ZipFile(a.master) as z:
                f, i, editions, counts = validate(z)
            result = {'validated_editions': len(editions), 'works': len(i['works']), 'coverage': counts, 'aristotle': f['aristotle']}
        print(json.dumps(result, ensure_ascii=False, indent=2))
    except (ValueError, KeyError, OSError, zipfile.BadZipFile) as e:
        p.exit(1, str(e) + '\n')


if __name__ == '__main__':
    main()
