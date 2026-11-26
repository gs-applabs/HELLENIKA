import pathlib, json, hashlib, zipfile
root=pathlib.Path(__file__).resolve().parents[1]
manifest=json.loads((root/'data/consolidated-manifest.json').read_text(encoding='utf-8'))
for name,expected in manifest.items():
    with (root/name).open('rb') as f: actual=hashlib.file_digest(f,'sha256').hexdigest()
    if actual!=expected: raise SystemExit('SHA256 mismatch: '+name)
with zipfile.ZipFile(root/'Hellenika.Desktop.Wpf/Data/hellenika-content.zip') as z:
    if z.testzip() is not None: raise SystemExit('Corpus CRC failure')
    c=json.loads(z.read('catalog.json'))
    assert len(c['works'])==4067 and len(c['authors'])==1362
    assert len({w['id'] for w in c['works']})==4067
    assert all(not w['id'].startswith('ci-') for w in c['works'])
    for w in c['works']:
        d=json.loads(z.read('editions/'+w['bundle']+'.json'))
        assert d['sections'],w['id']
print('Consolidated production data verified.')
