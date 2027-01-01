"""Static regression checks for book-layout requirements. Runtime tests run in Windows GitHub Actions."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]/'Hellenika.Desktop.Wpf'
files={n:(root/'Services'/n).read_text(encoding='utf-8') for n in ['A5BookPrintService.cs','GreekTypography.cs','ReadingExportService.cs']}
printcode=files['A5BookPrintService.cs']
assert 'continuation==0' in printcode and 'label+" · συνέχεια"' not in printcode
assert 'TextAlignment.Center' in printcode
assert 'tocPageText' in printcode and 'sectionPages' in printcode
assert 'button.Click+=' in printcode and 'navigate?.Invoke(target)' in printcode
assert 'new BookBackcoverView' in printcode and 'BackcoverPrintData' in printcode
assert 'GreekTypography.UpperTitle(work.Title)' in printcode
assert 'NonSpacingMark' in files['GreekTypography.cs']
assert 'PAGEREF' in files['ReadingExportService.cs']
assert 'header1.xml' in files['ReadingExportService.cs'] and 'footer1.xml' in files['ReadingExportService.cs']
assert '@top-center' in files['ReadingExportService.cs'] and '@bottom-center' in files['ReadingExportService.cs']
assert 'DisplayMemberPath="DisplayLabel"' in (root/'MainWindow.xaml').read_text(encoding='utf-8')
print('PASS A5 layout, click TOC with page numbers, no continued headings, actual backcover, centered running heads')
# 2026-11-25 recovered editorial requirements.
cover=(root/'Views/BookCoverView.xaml').read_text(encoding='utf-8')
lib=(root/'Services/LibraryRepository.cs').read_text(encoding='utf-8')
export=files['ReadingExportService.cs']
art=(root/'Services/CoverArtworkExport.cs').read_text(encoding='utf-8')
assert 'SeriesEmblem' in cover and 'AuthorPortrait' in cover and 'IllustrationCaption' not in cover
assert 'TryGetProperty("seal"' in lib and 'ΓΕΝΙΚΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ ΣΕΙΡΑΣ' in lib
assert 'SeriesSeal' in printcode and 'ΕΚΔΟΤΙΚΗ ΕΙΣΑΓΩΓΗ' in printcode
assert 'At(page,footer,Mm(19)' in printcode and 'At(page,running,Mm(19)' in printcode
assert 'Διαθέσιμες ενότητες' in printcode and 'Διαθέσιμες ενότητες' in export
assert 'word/styles.xml' in export and 'mirrorMargins' in export
assert 'File.Move(temporary,full,true)' in export
assert 'OEBPS/cover.png' in export and 'OEBPS/backcover.png' in export
assert 'properties=\'cover-image\'' in export and 'RenderTargetBitmap' in art
assert (root.parent/'docs/HELLENIKA-BOOK-EDITORIAL-CONTRACT-EL.md').exists()
print('PASS: recovered editorial contract, actual seal, shared cover rendering, centered page furniture and export consistency (static)')

# P0: all fixed-page formats are tied to the same physical A5 plan.
pdf=(root/'Services/DirectPdfExport.cs').read_text(encoding='utf-8')
word=(root/'Services/DocxBookArtwork.cs').read_text(encoding='utf-8')
assert 'TocTarget' in printcode and 'LeafInfo' in printcode
assert '/Subtype /Link' in pdf and '/Dest [' in pdf and '/ToUnicode' in pdf
# PDF and editable DOCX must both use the same measured plan and the selected typography.
assert 'DirectPdfExport.Save(A5BookPrintService.Build(work,detail,mode,typography:type)' in export
assert 'var plan=A5BookPrintService.Build(work,detail,mode,typography:type);' in export
assert 'word/media/cover.png' in export and 'word/media/backcover.png' in export
assert 'pageBreakBefore' in word and '5328000' in word and '7560000' in word
assert 'ExportPdf_OnClick(exportMode)' in (root/'MainWindow.xaml.cs').read_text(encoding='utf-8')
assert "class='backcover-text'" not in export
print('PASS: shared A5 page plan, direct PDF destinations, editable illustrated OOXML and single synopsis (static)')

# Owner-approved R4 single default layout and optional portrait.
import hashlib, xml.etree.ElementTree as ET
ns={'w':'http://schemas.microsoft.com/winfx/2006/xaml/presentation','x':'http://schemas.microsoft.com/winfx/2006/xaml'}
front=ET.fromstring(cover)
back=ET.parse(root/'Views/BookBackcoverView.xaml').getroot()
for face in (front,back):
    assert face.find(".//w:Image[@x:Name='SeriesEmblem']",ns) is not None
    assert face.find(".//w:Image[@x:Name='SeriesEmblem']",ns).get('Source') is None
    assert any(t.get('Text')=='Η ΒΙΒΛΙΟΘΗΚΗ ΤΗΣ ΕΛΛΗΝΙΚΗΣ ΣΚΕΨΗΣ' for t in face.iter('{'+ns['w']+'}TextBlock'))
    assert 'FrontArtwork' not in ET.tostring(face,encoding='unicode') and 'BackArtwork' not in ET.tostring(face,encoding='unicode')
assert front.find(".//w:Border[@x:Name='IllustrationSlot']",ns) is None
assert 'Binding CoverImage' not in cover and 'IllustrationCaption' not in cover
ornament=front.find(".//w:Canvas[@x:Name='TitleOrnament']",ns)
assert ornament is not None
assert float(ornament.get('Canvas.Top'))>469
assert front.find(".//w:TextBlock[@x:Name='TitleText']",ns).get('FontFamily')=='Georgia'
assert float(front.find(".//w:TextBlock[@x:Name='TitleText']",ns).get('FontSize'))==38
portrait=front.find(".//w:Border[@x:Name='PortraitSlot']",ns)
assert portrait is not None and 'Collapsed' in ET.tostring(portrait,encoding='unicode')
assert 'return null;' in lib[lib.index('public BitmapImage? PortraitFor'):lib.index('private BitmapImage? ImageByName')]
assert hashlib.sha256((root/'Resources/Delphic-E-Globe.jpg').read_bytes()).hexdigest()=='58d0ad2629b7ef1507d16eea5ded8571638ff4d929fe88e770e9e37510207f90'
assert printcode.count('SeriesCoverGuard.Validate(face)')==2
assert 'double dpi=300' in art and 'SeriesCoverGuard.Validate(element)' in art
assert 'page.Tag is "cover" or "backcover"?300:Dpi' in pdf
assert 'SeriesCoverGuard.VerifyFixture()' in (root/'App.xaml.cs').read_text(encoding='utf-8')
assert 'if(work.FrontArtwork==null)' not in (root/'MainWindow.xaml.cs').read_text(encoding='utf-8')
print('PASS: R5 Gamma common cover geometry, portrait absence, asset hash and print/export wiring (static)')

# Assembly-owned image stream must work in the xUnit entry assembly as well as the app.
assets=(root/'Services/SeriesCoverAssets.cs').read_text(encoding='utf-8')
assert 'GetManifestResourceStream("Hellenika.SeriesCover.R4.Emblem")' in assets
assert 'SHA256.HashData' in assets and 'image.Freeze()' in assets
assert 'LogicalName="Hellenika.SeriesCover.R4.Emblem"' in (root/'Hellenika.Desktop.Wpf.csproj').read_text(encoding='utf-8')
for name in ('BookCoverView','BookBackcoverView'):
    assert 'SeriesEmblem.Source=' in (root/f'Views/{name}.xaml.cs').read_text(encoding='utf-8')

# Owner-approved centered back-cover motif A, source SVG reproduced as vector Paths.
motif=back.find(".//w:Border[@x:Name='SeriesBackMotif']",ns)
copy=back.find(".//w:Border[@x:Name='SynopsisSlot']",ns)
assert motif is not None and copy is not None
motif_style=motif.find('w:Border.Style/w:Style',ns)
assert motif_style is not None
default_width=motif_style.find("w:Setter[@Property='Width']",ns)
default_left=motif_style.find("w:Setter[@Property='Canvas.Left']",ns)
medieval_trigger=motif_style.find('w:Style.Triggers/w:DataTrigger',ns)
wide=medieval_trigger.find("w:Setter[@Property='Width']",ns)
wide_left=medieval_trigger.find("w:Setter[@Property='Canvas.Left']",ns)
assert abs(float(default_width.get('Value'))*148/420-18)<.001
assert abs(float(wide.get('Value'))*148/420-34)<.001
assert abs(float(wide_left.get('Value'))+float(wide.get('Value'))/2-210)<.001
assert abs(float(motif.get('Height'))*148/420-19)<.001
assert abs(float(default_left.get('Value'))+float(default_width.get('Value'))/2-210)<.001
assert float(motif.get('Canvas.Top'))-float(copy.get('Canvas.Top'))-float(copy.get('Height'))>=2*420/148
ancient=motif.find(".//w:Canvas[@x:Name='AncientAmphora']",ns)
medieval=motif.find(".//w:Canvas[@x:Name='MedievalCodex']",ns)
assert ancient is not None and medieval is not None
assert len(list(ancient.iter('{'+ns['w']+'}Path')))==4
assert len(list(medieval.iter('{'+ns['w']+'}Path')))>=8
writing=motif.find(".//w:Canvas[@x:Name='MedievalWritingSet']",ns)
assert writing is not None
assert writing.find(".//w:Canvas[@x:Name='MedievalInkwell']",ns) is not None
assert writing.find(".//w:Path[@x:Name='QuillFeather']",ns) is not None
assert 'Binding IsMedievalSeries' in ET.tostring(writing,encoding='unicode')
assert 'Binding IsMedievalSeries' in ET.tostring(ancient,encoding='unicode')
assert 'Binding IsMedievalSeries' in ET.tostring(medieval,encoding='unicode')
for face in (front,back):
    surface=face.find(".//w:Grid[@x:Name='CoverSurface']",ns)
    assert surface is not None
    style=ET.tostring(surface.find('w:Grid.Style',ns),encoding='unicode')
    assert '#172E33' in style and '#481C2C' in style and 'Binding IsMedievalSeries' in style
assert front.find(".//*[@x:Name='SeriesBackMotif']",ns) is None
assert motif.get('ClipToBounds')=='True'
assert motif.find('w:Viewbox',ns).get('Stretch')=='Uniform'
assert abs(float(motif.get('Canvas.Top'))*148/420-162)<.001
print('PASS: centered option A vector motif geometry (static only)')

# Γ runtime navigation does not decode historical artwork. Source checks supplement native tests.
window=(root/'MainWindow.xaml.cs').read_text(encoding='utf-8')
vm=(root/'ViewModels/MainViewModel.cs').read_text(encoding='utf-8')
prepare=lib[lib.index('internal void PrepareCover'):lib.index('public BitmapImage? CoverFor')]
assert 'SeriesCoverAssets.Emblem' in prepare and 'PortraitFor(work)' in prepare
assert 'ImageByName(' not in prepare and 'CoverFor(' not in prepare
assert window.count('_repository.PrepareCover(work);')==4 and '_repository.CoverFor(' not in window
assert '_repository.PrepareCover(value)' in vm and '_repository.PrepareCover(work)' in vm and '_repository.CoverFor(' not in vm

# Both series share geometry; header, palette and back motif depend on classification.
assert 'Binding SeriesHeading' in cover
assert 'Binding SeriesHeading' in (root/'Views/BookBackcoverView.xaml').read_text(encoding='utf-8')
assert 'work.SeriesHeading' in art and 'data.SeriesHeading' in art
assert 'TitleLine(work.SeriesHeading' in printcode and 'paragraph(work.SeriesHeading' in export
