"""Create a tiny, intentionally synthetic corpus for *CI compilation only*.
DO NOT redistribute this test executable as a real Hellenika release.
Production WPF sources embed the actual 4,067-work v97.6 corpus instead.
"""
from pathlib import Path
import io, json, struct, zipfile, base64

base = Path(__file__).resolve().parents[1] / 'Hellenika.Desktop.Wpf'
data_dir = base / 'Data'
data_dir.mkdir(parents=True,exist_ok=True)
works = []
for i in range(4067):
    works.append({
        'id': f'ci-{i:04}', 'author': 'hgw' if i < 56 else 'other',
        'title': f'ΔΟΚΙΜΗ — ΜΗ ΔΙΑΝΕΜΕΤΕ {i}', 'en': f'CI synthetic entry {i}',
        'genre': 'CI', 'bundle': 'ci-synthetic',
        'translationCoverage': {'el': {'translated': 1, 'total': 1}, 'en': {'translated': 1, 'total': 1}}
    })
files = {
    'catalog.json': {'authors': {'hgw': {'name': 'Αριστοτέλης'}, 'other': {'name': 'Δοκιμαστικός'}}, 'works': works},
    'cover-designs.json': {'specific': {}, 'themes': {}, 'genres': {}, 'scenes': {}, 'portraits': {}},
    'editions/ci-synthetic.json': {
        'sections': [{'ref': '1', 'label': 'CI-1', 'grc': 'Ἡ δοκιμὴ οὐκ ἔστιν ἔργον.'}],
        'directGreek': {'sections': {'1': [{'text': 'Αυτό είναι μόνο δοκιμή.'}]}},
        'views': {'en': [{'ref': '1', 'en': 'CI test only.'}]}
    },
    'editorial/backcovers-v97.6.json': {'entries': {'ci-0000': {'paragraphs': ['Δοκιμή μόνο.', 'Δεν είναι αρχαίο έργο.']}}}
}
with zipfile.ZipFile(data_dir / 'hellenika-content.zip','w',zipfile.ZIP_DEFLATED,compresslevel=6) as out:
    for path,obj in files.items(): out.writestr(path,json.dumps(obj,ensure_ascii=False))
    out.writestr("art/lyceum.webp",base64.b64decode("UklGRh4AAABXRUJQVlA4TBEAAAAvD8ADAAdQnpKVov+BiOh/AAA="))

# Two tiny PDF fixtures; production resources contain the full original volumes.
pdf=b'%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Count 0/Kids[]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF\n'
for name in ('Manuscripts-Volume-A.pdf','Manuscripts-Volume-B.pdf'):
    (data_dir/name).write_bytes(pdf)

# Valid 16x16 32bpp ICO: single simple dark-gold swatch.
w,h=16,16
px=b''.join(bytes((45,169,210,255))*w for _ in range(h))
mask=b'\x00'*((w+31)//32*4*h)
bmp=struct.pack('<IiiHHIIiiII',40,w,h*2,1,32,0,len(px)+len(mask),0,0,0,0)
blob=bmp+px+mask
head=struct.pack('<HHH',0,1,1)+struct.pack('<BBBBHHII',w,h,0,0,1,32,len(blob),22)
(base/'Resources').mkdir(exist_ok=True)
icon = base/'Resources'/'Hellenika.ico'
if not icon.exists(): icon.write_bytes(head+blob)
print('CI fixture: synthetic catalog (4067 placeholder entries), never production')