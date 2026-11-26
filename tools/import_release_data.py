"""Import only the four manifest-pinned release data files, never source code."""
import pathlib, json, hashlib, zipfile, shutil, sys
root=pathlib.Path(__file__).resolve().parents[1]
manifest=json.loads((root/'data/consolidated-manifest.json').read_text(encoding='utf-8'))
with zipfile.ZipFile(sys.argv[1]) as z:
    if len(z.namelist())!=len(set(z.namelist())): raise SystemExit('Duplicate archive entry')
    for name,expected in manifest.items():
        with z.open(name) as f:
            if hashlib.file_digest(f,'sha256').hexdigest()!=expected: raise SystemExit('Data hash mismatch: '+name)
    for name in manifest:
        p=root/name; p.parent.mkdir(parents=True,exist_ok=True)
        temp=p.with_suffix(p.suffix+'.tmp')
        with z.open(name) as f,temp.open('wb') as out: shutil.copyfileobj(f,out)
        temp.replace(p)
print('Verified production data installed.')
