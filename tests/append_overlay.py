"""Append a versioned offline resource overlay to a compiled WPF EXE.
This program is intentionally independent of the Windows SDK.
"""
from pathlib import Path
import argparse, struct, zipfile, hashlib
MAGIC=b'HELLENIKA-OVL1!!'
assert len(MAGIC)==16
p=argparse.ArgumentParser()
p.add_argument('--exe',required=True,type=Path)
p.add_argument('--corpus',required=True,type=Path)
p.add_argument('--pdf-a',required=True,type=Path)
p.add_argument('--pdf-b',required=True,type=Path)
a=p.parse_args()
with zipfile.ZipFile(a.corpus) as z:
 assert z.testzip() is None, 'Corpus zip CRC failed'
def digest(path):
 with path.open("rb") as f: return hashlib.file_digest(f,"sha256").digest()
same=a.pdf_a.stat().st_size==a.pdf_b.stat().st_size and digest(a.pdf_a)==digest(a.pdf_b)
with a.exe.open('ab') as exe:
 for src in (a.corpus,a.pdf_a) if same else (a.corpus,a.pdf_a,a.pdf_b):
  with src.open('rb') as file:
   while chunk:=file.read(1<<20): exe.write(chunk)
 exe.write(struct.pack('<qqq',a.corpus.stat().st_size,a.pdf_a.stat().st_size,0 if same else a.pdf_b.stat().st_size))
 exe.write(MAGIC)
print('Appended offline corpus',a.corpus.stat().st_size,'bytes')