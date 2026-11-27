from pathlib import Path
from xml.etree import ElementTree
base=Path(__file__).resolve().parents[1]
src=base/'Hellenika.Desktop.Wpf'
ElementTree.parse(src/'MainWindow.xaml')
ElementTree.parse(src/'App.xaml')
for fragment in ('ItemsSource="{Binding TableOfContents}"','SelectedIndex="{Binding TocSelectedIndex','DisplayMemberPath="DisplayLabel"'):
    assert fragment in (src/'MainWindow.xaml').read_text(encoding='utf-8'),fragment
vm=(src/'ViewModels/MainViewModel.cs').read_text(encoding='utf-8')
assert 'public IReadOnlyList<ReadingSection> TableOfContents' in vm
assert 'public int TocSelectedIndex' in vm
exports=(src/'Services/ReadingExportService.cs').read_text(encoding='utf-8')
for fragment in ('ΠΕΡΙΕΧΟΜΕΝΑ','book.xhtml#','sec_{index+1:D5}','href=\'#','<nav id='):
    assert fragment in exports,fragment
print('PASS: WPF TOC control and TXT/HTML/EPUB/DOCX export links')