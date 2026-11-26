"""Append an external Inno Setup and two offline data files to a Windows bootstrap."""
import argparse, pathlib, hashlib, struct, shutil, os
p=argparse.ArgumentParser()
for name in ('bootstrap','setup','corpus','manuscript','output'):
    p.add_argument('--'+name,required=True,type=pathlib.Path)
a=p.parse_args()
magic=b'HELLENIKA-SETUP!'
assert len(magic)==16
sources=[a.setup,a.corpus,a.manuscript]
def digest(path):
    with path.open('rb') as f: return hashlib.file_digest(f,'sha256').digest()
assert all(0<x.stat().st_size<=1024**3 for x in sources)
assert len({x.resolve() for x in [a.bootstrap,*sources,a.output]})==5
assert a.bootstrap.open('rb').read(2)==b'MZ' and a.setup.open('rb').read(2)==b'MZ'
lengths=[x.stat().st_size for x in sources]
hashes=[digest(x) for x in sources]
a.output.parent.mkdir(parents=True,exist_ok=True)
temp=a.output.with_suffix(a.output.suffix+'.tmp')
try:
    with temp.open('wb') as out:
        for path in [a.bootstrap,*sources]:
            with path.open('rb') as f: shutil.copyfileobj(f,out,1024*1024)
        out.write(struct.pack('<qqq',*lengths)+b''.join(hashes)+magic)
    assert temp.stat().st_size==a.bootstrap.stat().st_size+sum(lengths)+136
    os.replace(temp,a.output)
finally:
    temp.unlink(missing_ok=True)
print('Setup package:',a.output,'SHA256',digest(a.output).hex())
