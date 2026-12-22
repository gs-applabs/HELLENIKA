"""R4.1 preview 01–05 source gate; not a substitute for Windows visual acceptance."""
from pathlib import Path
import hashlib, re, struct, xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
base = next(root / name for name in ('Hellenika.Desktop.Wpf', 'PGK.Desktop.Wpf') if (root / name).is_dir())
h = base.name.startswith('Hellenika')
main = (base / 'MainWindow.xaml').read_text(encoding='utf-8-sig')
code = (base / 'MainWindow.xaml.cs').read_text(encoding='utf-8-sig')
# Event handlers may be split into compile-time partial MainWindow files.
handler_code = code + '\n' + '\n'.join(text for p in sorted(base.glob('MainWindow.*.cs'))
    if p.name != 'MainWindow.xaml.cs' and 'partial class MainWindow' in (text := p.read_text(encoding='utf-8-sig')))
icons = (base / 'Resources/App15Icons.xaml').read_text(encoding='utf-8-sig')
motion = (base / 'Views/App15IconMotion.cs').read_text(encoding='utf-8-sig')
theme = (base / ('Services/ThemeManager.cs' if h else 'Services/ThemePalette.cs')).read_text(encoding='utf-8-sig')
project = (base / (base.name + '.csproj')).read_text(encoding='utf-8-sig')
main_xml, icon_xml = ET.fromstring(main), ET.fromstring(icons)
x = '{http://schemas.microsoft.com/winfx/2006/xaml}'
keys = [e.get(x+'Key') for e in icon_xml if e.get(x+'Key')]
assert len(keys) == len(set(keys)), 'Duplicate icon resources'
refs = set(re.findall(r'\{StaticResource (App15\w+)\}', main + icons))
assert refs <= set(keys), refs - set(keys)
for event in re.findall(r'\s(?:Click|KeyDown|Closing|SelectionChanged|TextChanged|Checked|Unchecked|MouseDoubleClick|ScrollChanged)="(\w+)"', main):
    assert re.search(r'\b' + re.escape(event) + r'\s*\(', handler_code), event
assert 'App15-preview.ico' in project and 'App15-preview.ico' in main
ico = (base / 'Resources/App15-preview.ico').read_bytes()
reserved, kind, count = struct.unpack_from('<HHH', ico)
assert (reserved,kind,count) == (0,1,7)
sizes = []
end = 6 + 16 * count
for n in range(count):
    w, hgt, colors, reserved, planes, depth, size, offset = struct.unpack_from('<BBBBHHII', ico, 6 + 16*n)
    w, hgt = w or 256, hgt or 256
    assert w == hgt and planes == 1 and depth == 32 and offset >= end
    assert offset + size <= len(ico)
    header, dw, dh = struct.unpack_from('<Iii', ico, offset)
    assert header == 40 and dw == w and dh == hgt*2
    alpha = ico[offset+40+3:offset+40+w*hgt*4:4]
    assert len(alpha)==w*hgt and max(alpha)==255 and min(alpha)==0
    sizes.append(w); end = offset + size
assert sizes == [16,24,32,48,64,128,256] and end == len(ico)
svg = ET.parse(base / 'Resources/App15-preview.svg').getroot()
assert svg.get('viewBox') == '0 0 128 128'
# HELLENIKA now has an explicitly admitted exact 0.7.0 pin; keep PGK's
# existing independent contract untouched when this shared check is reused.
expected = '308dc500b729cbdac19b126d841d52ddedc7925af32b3da2e138eecbd3e91590' if h else '7dba792bc8721780ef1f405ce485a4e7798d7ae316d3dfbfe58b5049a9c086ab'
assert hashlib.sha256((base/'libs/Opsis.UI.Wpf.dll').read_bytes()).hexdigest() == expected
if h:
    pin=ET.parse(base/'OpsisWpfPin.props').getroot().find('PropertyGroup')
    assert pin.findtext('OpsisWpfPinnedFileVersion')=='0.7.0.0'
    assert pin.findtext('OpsisWpfPinnedSha256').lower()==expected
for marker in ('UserReduced','ClientAreaAnimation','HighContrast','PreferenceChanged-=Refresh','menuItem.Click-=Click','BeginAnimation','Reset()'):
    assert marker in motion, marker
for marker in ('HeaderBrand15','HeaderActions15','Grid.SetColumnSpan(HeaderActions15','VerifyApp15Chrome','Μειωμένη κίνηση'):
    assert marker in main + code, marker
assert 'ReaderColors' in theme and 'ReaderPaper' in main+code+theme
def lum(v):
    c = [int(v[i:i+2],16)/255 for i in (1,3,5)]
    return sum(a*(b/12.92 if b<=.04045 else ((b+.055)/1.055)**2.4) for a,b in zip((.2126,.7152,.0722),c))
for paper, ink in (('#FFFCF6','#34322C'),('#F2E8D1','#514330'),('#20262D','#E8E3D8')):
    assert paper in theme and ink in theme
    a,b=sorted((lum(paper),lum(ink)),reverse=True)
    assert (a+.05)/(b+.05)>=4.5
print('PASS: R4.1 01–05 source contracts — ICO, SVG, exact shared WPF DLL, icon resources, handlers, motion policy, reader paper and adaptive header')

if h:
    popup = next(e for e in main_xml.iter() if e.get(x+'Name')=='TypographyPopup')
    assert popup.get('Placement')=='Bottom' and popup.get('PlacementTarget')=='{Binding ElementName=TypographyButton15}'
    assert 'TypographyPopup_OnOpened' in code and 'TypographyPopup_OnKeyDown' in code
    assert 'PolytonicSample.TextAlignment=typography.Alignment' in code and 'PolytonicSample.IsHyphenationEnabled=typography.Hyphenation' in code
