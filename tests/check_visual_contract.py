"""Fail fast on accidental regression to cropped covers and separate PDF button."""
from pathlib import Path
import xml.etree.ElementTree as ET
base=Path(__file__).resolve().parents[1]/'Hellenika.Desktop.Wpf'
main=(base/'MainWindow.xaml').read_text(encoding='utf-8')
cover=(base/'Views/BookCoverView.xaml').read_text(encoding='utf-8')
code=(base/'MainWindow.xaml.cs').read_text(encoding='utf-8')
# MainWindow event handlers may live in compiled partial-class files.
handler_code=code+'\n'+'\n'.join(p.read_text(encoding='utf-8-sig') for p in sorted(base.glob('MainWindow.*.cs')) if p.name!='MainWindow.xaml.cs' and 'partial class MainWindow' in p.read_text(encoding='utf-8-sig'))
ET.fromstring(main);ET.fromstring(cover)
assert 'Stretch="UniformToFill"' not in main+cover, 'Cover image must never crop'
assert 'Stretch="Uniform"' in cover, 'Missing full-scene layout'
assert 'BookCoverView' in main and 'BookCoverView' in (base/'Services/A5BookPrintService.cs').read_text(encoding='utf-8'), 'Use same cover on screen and print'
assert 'PrintPdf_OnClick(exportMode)' in code and 'ExportFormat_OnClick' in code
assert 'ExportMenuButton' in main and 'Content="⎙  PDF"' not in main, 'Export buttons must be merged'
assert main.count('Tag="pdf|')==5
assert 'Α5' in main and 'AuthorPortrait' in cover and 'TitleOrnament' in cover and 'Binding CoverImage' not in cover
print('PASS: WPF cover/export visual contract')

# v0.6: Alphabetical author/work catalogs, editorial backcovers, notes and running print heads.
book=(base/'Views/BookBackcoverView.xaml').read_text(encoding='utf-8')
ET.fromstring(book)
# Owner 2027-01-01: preserve ancient teal; medieval navy must not reuse PGK burgundy.
series_bg=['#172E33','#24365B']
for face in (cover,book):
    root=ET.fromstring(face)
    xns={'w':'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
    surface=root.find('.//w:Grid',xns)
    style=surface.find('w:Grid.Style/w:Style',xns)
    assert style.find('w:Setter',xns).get('Value')==series_bg[0]
    trigger=style.find('w:Style.Triggers/w:DataTrigger',xns)
    assert trigger.get('Binding')=='{Binding IsMedievalSeries}' and trigger.get('Value')=='True'
    assert trigger.find('w:Setter',xns).get('Value')==series_bg[1]
    assert not any(token in face for token in ('#481C2C','#311320','#703047')), 'Retired burgundy palette'
models=(base/'ViewModels/MainViewModel.cs').read_text(encoding='utf-8')
printcode=(base/'Services/BookHeaderFooterPaginator.cs').read_text(encoding='utf-8')
index=(base/'Services/GreekAlphabet.cs').read_text(encoding='utf-8')
for expected in ['ShowAuthorsCommand','AuthorItems','AlphabetLetters','WorksVisibility','AuthorsVisibility','FilterLetterCommand','SelectedAuthorUpper','SelectedTitleUpper','SectionExplanation']:
    assert expected in models,expected
assert 'GreekAlphabet.Key' in models and 'NormalizationForm.FormD' in index
assert 'Stretch="Uniform"' in book and 'BackcoverOne' in book and 'BackcoverTwo' in book
assert 'BookBackcoverView' in main and 'SelectedAuthorUpper' in main and 'SelectedTitleUpper' in main
assert 'A5BookPrintService' in code and 'BookBackcoverView' in main
assert 'ΣΗΜΕΙΩΣΕΙΣ' in printcode and 'footerNote' in printcode
import os, struct, hashlib
icon=(base/'Resources/Hellenika.ico').read_bytes()
reserved,kind,count=struct.unpack_from('<HHH',icon)
assert reserved==0 and kind==1 and count>0, 'Valid ICO required'
for i in range(count):
    size,offset=struct.unpack_from('<II',icon,6+16*i+8)
    assert size>0 and offset+size<=len(icon), 'Invalid icon image range'
if os.environ.get('HELLENIKA_PRODUCTION')=='1':
    assert hashlib.sha256(icon).hexdigest()=='396fbc303ba106d43a4a0739fc0a37d8ac1bb808513515e6aca0f579877abb81', 'Original full-resolution branded icon required'

print('PASS: A-Z author/work browsing, full backcover, running heads, section notes, redesigned icon')
# Reading-first WPF layout and shared Opsis resources.
app=(base/'App.xaml').read_text(encoding='utf-8')
# Opsis.UI 0.7.0 preserves the 0.6.1 ABI and existing assembly pack URIs.
# Check the actual XAML merge order and pinned DLL, rather than expecting a retired URI.
import json
app_xml=ET.fromstring(app)
ns={'w':'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
merged=app_xml.findall('w:Application.Resources/w:ResourceDictionary/w:ResourceDictionary.MergedDictionaries/w:ResourceDictionary',ns)
sources=[entry.get('Source') for entry in merged]
required=['/Opsis.UI.Wpf;component/Themes/opsis-ui6-light.xaml',
          '/Opsis.UI.Wpf;component/Themes/Controls.xaml',
          'Resources/OpsisControls.xaml']
assert all(uri in sources for uri in required), f'Missing Opsis WPF resources: {sources}'
assert [sources.index(uri) for uri in required]==sorted(sources.index(uri) for uri in required), 'Opsis theme must precede controls and local overrides'
assert 'Resources/OpsisUI.xaml' not in sources, 'Legacy 0.6.0 dictionary must not replace the certified WPF library'
ET.parse(base/'Resources/OpsisControls.xaml')
manifest=json.loads((base/'libs/Opsis.UI.Wpf.manifest.json').read_text(encoding='utf-8-sig'))
dll=base/'libs/Opsis.UI.Wpf.dll'
pin=ET.parse(base/'OpsisWpfPin.props').getroot().find('PropertyGroup')
assert manifest['version']=='0.7.0' and manifest['fileVersion']=='0.7.0.0' and manifest['assemblyVersion']=='0.6.1.0' and manifest['targetFramework']=='net11.0-windows', 'Wrong Opsis WPF manifest'
digest=hashlib.sha256(dll.read_bytes()).hexdigest()
assert digest==manifest['sha256'].lower()==pin.findtext('OpsisWpfPinnedSha256').lower()=='2361d9aa10c08faa7d6854e59b11920e846f85728e69803839940984b201fa51', 'Opsis WPF DLL hash mismatch'
assert pin.findtext('OpsisWpfPinnedFileVersion')==manifest['fileVersion']
assert pin.findtext('OpsisWpfPinnedSource')==manifest['source']
admission=json.loads((base/'libs/Opsis.UI.Wpf.admission.json').read_text(encoding='utf-8'))
assert admission['fileVersion']==manifest['fileVersion'] and admission['sha256']==digest
assert admission['producerCommit']==manifest['source'] and str(admission['producerRun'])==str(manifest['run'])
assert admission['transferCommit']==pin.findtext('OpsisWpfPinnedDeliveryCommit')
assert admission['scope']=='HELLENIKA normal build: official stable upstream WPF dependency'
assert hashlib.sha1(f'blob {dll.stat().st_size}\0'.encode()+dll.read_bytes()).hexdigest()==admission['gitBlob']
project=(base/'Hellenika.Desktop.Wpf.csproj').read_text(encoding='utf-8')
project_xml=ET.fromstring(project)
references=project_xml.findall('./ItemGroup/Reference')
assert any(r.get('Include') in ('Opsis.UI.Wpf','$(OpsisWpfDll)') and r.findtext('HintPath')=='$(OpsisWpfDll)' and r.findtext('Private')=='true' for r in references), 'Missing exact pinned assembly reference'
targets={t.get('Name'):t for t in project_xml.findall('Target')}
assert 'RequirePinnedOpsisWpf' in targets and 'VerifyDeployedOpsisWpf' in targets and 'VerifyOpsisWpf070ProductVersion' in targets, 'Missing WPF admission or deployed verification'
for marker in ['OpsisWpfPinnedSha256','OpsisWpfExpectedSha256','GetAssemblyIdentity','_OpsisWpfActualHash','_OpsisWpfDeployedHash','0.7.0.0','RejectUnpromotedWpfCandidatePublish']:
    assert marker in project, marker
for fragment in ['OpsisPrimaryButtonStyle','#263A40','#C6AD81','#F5F2EB','#F2E8D1']:
    assert fragment in app,fragment
for fragment in ['NavigationPanel','LibraryPanel','ReaderPanel','TocPanel','SyncScroll','OpsisCardStyle']:
    assert fragment in main,fragment
for fragment in ['ToggleNavigation_OnClick','ToggleToc_OnClick','ReaderScroll_OnChanged','ScrollToVerticalOffset']:
    assert fragment in code,fragment
assert 'EnglishTranslated' in (base/'Models/LibraryModels.cs').read_text(encoding='utf-8')
print('PASS: shared Opsis WPF resources, reader-first layout, bilingual coverage and scroll controls')

# Reader state, tabs and safe keyboard navigation.
state=(base/'Services/ReaderStateStore.cs').read_text(encoding='utf-8')
for marker in ['Positions','PositionFor','Favorites','ToggleFavorite']:
    assert marker in state,marker
for marker in ['OpenTabs','ActiveTab','CloseTabCommand','FavoritesCommand','SelectedGenre','SelectedCoverage']:
    assert marker in models,marker
for marker in ['DistractionFree_OnClick','ReaderTab_OnChanged','ReaderTypography_OnChanged','LibrarySelection_OnChanged','Key.F10']:
    assert marker in code,marker
for marker in ['ShellHeader','ShellFooter','ReaderTools','ReaderActions','FontChoice','MarginChoice']:
    assert marker in main,marker
# Verify that named event handlers in XAML actually exist in the code-behind.
import re
for event in re.findall(r'(?:Click|KeyDown|SelectionChanged|TextChanged|MouseDoubleClick)="([A-Za-z_][A-Za-z_0-9]*)"',main):
    assert re.search(r'\b'+re.escape(event)+r'\s*\(',handler_code),event
print('PASS: per-work position persistence, reader tabs, favorites, focus and event wiring')

# Triple reading, local collections and installed speech engines.
for marker in ['ThirdReader','ThirdColumnWidth','SetTripleCommand','Collections_OnClick','Speak_OnClick','StopSpeech_OnClick']:
    assert marker in main,marker
for marker in ['IsTriple','ThirdText','SpeechText','CollectionNames','ShowCollection','ToggleCollectionWork']:
    assert marker in models,marker
for marker in ['CreateCollection','DeleteCollection','CollectionContains','ToggleCollectionWork']:
    assert marker in state,marker
speech=(base/'Services/LocalSpeech.cs').read_text(encoding='utf-8')
assert 'SAPI.SpVoice' in speech and 'GetVoices' in speech and 'TwoLetterISOLanguageName' in speech
assert 'http://' not in speech and 'https://' not in speech
print('PASS: three-language screen mode, local collections and installed speech voices (static contract)')

# Offline reference tools and sourced chronology.
refs=(base/'Services/ReferenceTools.cs').read_text(encoding='utf-8')
repo=(base/'Services/LibraryRepository.cs').read_text(encoding='utf-8')
for marker in ['Reference_OnClick','Chronology_OnClick','RelatedWork_OnClick','ReaderSelection_OnChanged']:
    assert marker in main and marker in code,marker
for marker in ['Normalize','ConcordanceHit','AuthorPeriod','Brooklyn College Library']:
    assert marker in refs,marker
assert 'RelatedWorkId' in repo and 'OpenRelatedWork' in models
print('PASS: offline reference tools, source attribution, and related-work navigation (static contract)')

# Paragraph comparison and durable color annotations.
annotations=(base/'Services/ReadingAnnotations.cs').read_text(encoding='utf-8')
for marker in ['ParagraphComparison_OnClick','Highlights_OnClick']:
    assert marker in main and marker in code,marker
for marker in ['EnglishSource','modern_greek','el.Length==en.Length','SHA256.HashData','Fingerprint','ReadingHighlight']:
    assert marker in annotations,marker
for marker in ['HighlightsFor','AddHighlight','RemoveHighlight']:
    assert marker in state,marker
assert 'EnglishSource=englishSources' in repo
print('PASS: provenance-aware comparison and persistent annotation contract')


# Isolated 1.5 preview: additional source gate, without replacing existing contracts.
import runpy
runpy.run_path(str(Path(__file__).with_name("check_app15_ui_contract.py")), run_name="__main__")
