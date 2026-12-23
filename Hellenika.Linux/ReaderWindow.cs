using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Linux;

internal sealed class ReaderWindow : Window
{
    private static readonly string[] Modes = ["Αρχαίο", "Νέα ελληνικά", "English", "Παράλληλα", "Παράλληλα · English", "Τρεις γλώσσες"];
    private static readonly string[] Scopes = ["Όλα τα έργα", "Αγαπημένα", "Πρόσφατα"];
    private static readonly FontFamily Serif = new("Noto Serif, DejaVu Serif, Liberation Serif");

    private readonly LibraryRepository _repository;
    private readonly ReaderStateStore _state;
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromSeconds(5) };

    private readonly TextBox _filter = new() { PlaceholderText = "Αναζήτηση έργου ή συγγραφέα" };
    private readonly ComboBox _scope = new() { ItemsSource = Scopes, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ListBox _works = new();
    private readonly TextBlock _count = new() { Opacity = .7, TextWrapping = TextWrapping.Wrap };

    private readonly Image _cover = new() { Width = 74, Height = 104, Stretch = Stretch.UniformToFill };
    private readonly TextBlock _title = new() { FontSize = 24, TextWrapping = TextWrapping.Wrap, FontFamily = Serif };
    private readonly TextBlock _author = new() { Opacity = .8 };
    private readonly ComboBox _mode = new() { ItemsSource = Modes, Width = 200 };
    private readonly ComboBox _section = new() { Width = 240 };
    private readonly ToggleButton _favorite = new() { Content = "Αγαπημένο" };
    private readonly ToggleButton _bookmark = new() { Content = "Σελιδοδείκτης" };
    private readonly ColumnDefinitions _columns = new("*,*,*");
    private readonly TextBlock[] _headers = [new(), new(), new()];
    private readonly SelectableTextBlock[] _texts = [new(), new(), new()];
    private readonly Grid[] _panes = new Grid[3];
    private readonly ScrollViewer[] _scrolls = new ScrollViewer[3];
    private readonly TextBox _note = new() { PlaceholderText = "Σημείωση για αυτή την ενότητα", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90 };
    private readonly TextBlock _about = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _sources = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Opacity = .75 };

    private readonly TextBox _query = new() { PlaceholderText = "Λέξη ή φράση σε όλο το σώμα κειμένων" };
    private readonly CheckBox _wholeWord = new() { Content = "Ολόκληρη λέξη" };
    private readonly ListBox _hits = new();
    private readonly TextBlock _searchStatus = new() { Opacity = .75, TextWrapping = TextWrapping.Wrap };
    private readonly Button _searchButton = new() { Content = "Αναζήτηση" };
    private readonly TabControl _tabs = new();
    private CancellationTokenSource? _search;
    // The corpus scan runs on a worker thread and the repository is not thread
    // safe, so the scan has its own instance over the same read-only archive.
    private LibraryRepository? _scanRepository;

    private WorkRecord? _work;
    private BookDetail? _book;
    private double _fontSize = 20;
    private bool _loading;

    public ReaderWindow()
    {
        _repository = new LibraryRepository(OverlayResources.OpenLibrary());
        _state = ReaderStateStore.Open();
        Title = "HELLENIKA · Αρχαία ελληνική βιβλιοθήκη";
        using (var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://hellenika/Assets/app.ico"))) Icon = new WindowIcon(icon);
        Width = 1280; Height = 800; MinWidth = 960; MinHeight = 620;

        _works.ItemTemplate = new FuncDataTemplate<WorkRecord>((w, _) => w == null ? new TextBlock() : new StackPanel
        {
            Children =
            {
                new TextBlock { Text = w.Title, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = w.AuthorName + " · " + w.CoverageText, FontSize = 11, Opacity = .65, TextWrapping = TextWrapping.Wrap }
            }
        });
        _hits.ItemTemplate = new FuncDataTemplate<CorpusScanner15.Hit>((h, _) => new TextBlock { Text = h?.Caption ?? "", TextWrapping = TextWrapping.Wrap });

        var library = new DockPanel { Margin = new Thickness(10) };
        var top = new StackPanel { Spacing = 6, Children = { _filter, _scope, _count } };
        DockPanel.SetDock(top, Dock.Top);
        library.Children.Add(top);
        library.Children.Add(_works);

        _tabs.ItemsSource = new[]
        {
            new TabItem { Header = "Ανάγνωση", Content = BuildReader() },
            new TabItem { Header = "Αναζήτηση", Content = BuildSearch() },
            new TabItem { Header = "Έργο & πηγές", Content = new ScrollViewer { Content = new StackPanel { Margin = new Thickness(16), Spacing = 16, Children = { _about, _sources } } } }
        };

        var root = new Grid { ColumnDefinitions = new("300,4,*") };
        root.Children.Add(library);
        var splitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns };
        Grid.SetColumn(splitter, 1); root.Children.Add(splitter);
        Grid.SetColumn(_tabs, 2); root.Children.Add(_tabs);
        Content = root;

        _filter.TextChanged += (_, _) => Filter();
        _scope.SelectionChanged += (_, _) => Filter();
        _works.SelectionChanged += (_, _) => { if (_works.SelectedItem is WorkRecord w) Open(w, null); };
        _section.SelectionChanged += (_, _) => Render();
        _mode.SelectionChanged += (_, _) => Render();
        _favorite.Click += (_, _) => { if (_work != null) { _state.ToggleFavorite(_work.Id); Report(); } };
        _bookmark.Click += (_, _) => { if (_work != null && Current is { } s) { _state.ToggleBookmark(_work.Id, s.Ref); Report(); } };
        _searchButton.Click += async (_, _) => await Search();
        _query.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await Search(); };
        _hits.DoubleTapped += (_, _) => OpenHit();
        _hits.KeyDown += (_, e) => { if (e.Key == Key.Enter) OpenHit(); };
        _autosave.Tick += (_, _) => { if (!_state.Flush()) Report(); };
        _autosave.Start();
        KeyDown += Shortcuts;
        Closing += (_, _) => { SaveNote(); _state.Flush(); _search?.Cancel(); };

        _loading = true;
        var last = _repository.Works.FirstOrDefault(w => w.Id == _state.LastWork);
        _mode.SelectedIndex = 3;
        Filter();
        _loading = false;
        Open(last ?? _repository.Works.First(w => w.GreekTranslated > 0 && _repository.HasInstalledEdition(w)), null);
        _status.Text = _state.LoadWarning;
        if (Program.Screenshot is { } path) Opened += (_, _) => DispatcherTimer.RunOnce(() => Capture(path), TimeSpan.FromSeconds(2));
    }

    private ReadingSection? Current => _book != null && _section.SelectedIndex >= 0 && _section.SelectedIndex < _book.Sections.Count
        ? _book.Sections[_section.SelectedIndex] : null;

    private Control BuildReader()
    {
        var previous = new Button { Content = "‹ Προηγούμενη" };
        var next = new Button { Content = "Επόμενη ›" };
        var smaller = new Button { Content = "Α−" };
        var larger = new Button { Content = "Α+" };
        var theme = new Button { Content = "Φωτεινό / σκοτεινό" };
        var copy = new Button { Content = "Αντιγραφή με παραπομπή" };
        var export = new Button { Content = "Εξαγωγή TXT" };
        previous.Click += (_, _) => Move(-1);
        next.Click += (_, _) => Move(1);
        smaller.Click += (_, _) => Resize(-2);
        larger.Click += (_, _) => Resize(2);
        theme.Click += (_, _) => Application.Current!.RequestedThemeVariant =
            ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
        copy.Click += async (_, _) => await Copy();
        export.Click += async (_, _) => await Export();
        var pdf = new Button { Content = "Εξαγωγή PDF" };
        var print = new Button { Content = "Εκτύπωση…" };
        pdf.Click += async (_, _) => await ExportPdf();
        print.Click += async (_, _) => await Print();

        var bar = new WrapPanel { Margin = new Thickness(0, 6), ItemSpacing = 6, LineSpacing = 6 };
        bar.Children.AddRange([_mode, previous, _section, next, smaller, larger, _favorite, _bookmark, copy, export, pdf, print, theme]);
        var heading = new DockPanel();
        var cover = new Border { Child = _cover, Margin = new Thickness(0, 0, 12, 0) };
        DockPanel.SetDock(cover, Dock.Left);
        heading.Children.Add(cover);
        heading.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, _author } });

        var text = new Grid { ColumnDefinitions = _columns };
        for (int i = 0; i < 3; i++)
        {
            _headers[i].FontWeight = FontWeight.SemiBold;
            _texts[i].TextWrapping = TextWrapping.Wrap;
            _texts[i].FontFamily = Serif;
            _texts[i].Margin = new Thickness(0, 0, 18, 0);
            _scrolls[i] = new ScrollViewer { Content = _texts[i] };
            _panes[i] = new Grid { RowDefinitions = new("Auto,*"), Margin = new Thickness(8, 4) };
            _panes[i].Children.Add(_headers[i]);
            Grid.SetRow(_scrolls[i], 1); _panes[i].Children.Add(_scrolls[i]);
            Grid.SetColumn(_panes[i], i); text.Children.Add(_panes[i]);
        }

        var page = new DockPanel { Margin = new Thickness(12) };
        var head = new StackPanel { Children = { heading, bar } };
        DockPanel.SetDock(head, Dock.Top); page.Children.Add(head);
        var foot = new StackPanel { Spacing = 4, Children = { _note, _status } };
        DockPanel.SetDock(foot, Dock.Bottom); page.Children.Add(foot);
        page.Children.Add(text);
        _note.LostFocus += (_, _) => SaveNote();
        return page;
    }

    private Control BuildSearch()
    {
        var panel = new DockPanel { Margin = new Thickness(12) };
        var row = new DockPanel();
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(8, 0, 0, 0), Children = { _wholeWord, _searchButton } };
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right); row.Children.Add(_query);
        var top = new StackPanel { Spacing = 6, Children = { row, _searchStatus } };
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);
        panel.Children.Add(_hits);
        return panel;
    }

    private void Filter()
    {
        var words = GreekAlphabet.Words(_filter.Text);
        IEnumerable<WorkRecord> list = _scope.SelectedIndex switch
        {
            1 => _repository.Works.Where(w => _state.IsFavorite(w.Id)),
            2 => _state.PersonalReferences15().Where(p => p.Kind == "Θέση").Select(p => p.Work)
                    .Select(id => _repository.Works.FirstOrDefault(w => w.Id == id)).OfType<WorkRecord>(),
            _ => _repository.Works
        };
        var shown = list.Where(w => GreekAlphabet.HasAll(w.SearchKey, words)).ToArray();
        _works.ItemsSource = shown;
        _count.Text = $"{shown.Length:N0} έργα · μεταφραστικό πέρασμα P{_repository.TranslationPass}";
    }

    private void Open(WorkRecord work, string? reference)
    {
        if (_work?.Id == work.Id && reference == null) return;
        SaveNote();
        if (!_repository.HasInstalledEdition(work)) { _status.Text = "Η έκδοση «" + work.Title + "» δεν περιλαμβάνεται στο τοπικό αρχείο."; return; }
        BookDetail book;
        try { book = _repository.ReadBook(work); }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException) { _status.Text = ex.Message; return; }
        _loading = true;
        _work = work; _book = book;
        _state.RecordOpened(work.Id);
        _title.Text = work.DisplayTitle;
        _author.Text = work.DisplayAuthor + " · " + work.CoverageText;
        _cover.Source = work.CoverImage ??= _repository.CoverFor(work);
        _favorite.IsChecked = _state.IsFavorite(work.Id);
        _section.ItemsSource = book.Sections.Select(s => s.DisplayLabel).ToArray();
        var wanted = reference ?? _state.PositionFor(work.Id);
        var index = book.Sections.Select((s, i) => (s.Ref, i)).FirstOrDefault(p => p.Ref == wanted).i;
        _section.SelectedIndex = book.Sections.Count > 0 ? index : -1;
        _about.Text = string.Join("\n\n", book.BackcoverParagraphs.Append(book.EditorialNote).Where(s => s.Length > 0));
        _loading = false;
        Render();
    }

    private string _noteKeyWork = "", _noteKeyRef = "";

    private void SaveNote()
    {
        if (_noteKeyWork.Length == 0 || (_note.Text ?? "") == _state.GetNote(_noteKeyWork, _noteKeyRef)) return;
        if (!_state.SaveNote(_noteKeyWork, _noteKeyRef, _note.Text ?? "")) Report();
    }

    private (string Header, string Text)[] Panes(ReadingSection s)
    {
        var greek = (s.HasRecoveredSource ? "Αποκατεστημένη ανάγνωση · ΠΡΟΧΕΙΡΗ" : "Αρχαίο πρωτότυπο", s.Ancient);
        var modern = ("Νεοελληνική απόδοση" + (s.ModernDraft && s.Modern.Length > 0 ? " · πρόχειρη" : ""),
            s.Modern.Length > 0 ? s.Modern : "Δεν έχει μεταφραστεί στα νέα ελληνικά η συγκεκριμένη ενότητα.");
        var english = ("English" + (s.EnglishDraft && s.English.Length > 0 ? " · draft" : ""),
            s.English.Length > 0 ? s.English : "No English translation for this section yet.");
        return _mode.SelectedIndex switch
        {
            0 => [greek], 1 => [modern], 2 => [english], 4 => [greek, english], 5 => [greek, modern, english], _ => [greek, modern]
        };
    }

    private void Render()
    {
        if (_loading || _work == null || _book == null || Current is not { } section) return;
        SaveNote();
        var panes = Panes(section);
        for (int i = 0; i < 3; i++)
        {
            bool on = i < panes.Length;
            _columns[i].Width = new GridLength(on ? 1 : 0, GridUnitType.Star);
            _panes[i].IsVisible = on;
            if (!on) continue;
            _headers[i].Text = panes[i].Header;
            _texts[i].Text = panes[i].Text;
            _texts[i].FontSize = _fontSize;
            _scrolls[i].Offset = default;
        }
        _noteKeyWork = _work.Id; _noteKeyRef = section.Ref;
        _note.Text = _state.GetNote(_work.Id, section.Ref);
        _bookmark.IsChecked = _state.IsBookmarked(_work.Id, section.Ref);
        _sources.Text = BookDetail.SourcesHeading + "\n\n" + _book.SourcesText(Modes[Math.Max(0, _mode.SelectedIndex)])
            + (section.EditionExplanation.Length > 0 ? "\n\n" + section.EditionExplanation : "");
        _state.SavePosition(_work.Id, section.Ref, Modes[Math.Max(0, _mode.SelectedIndex)], _fontSize);
    }

    private void Move(int step)
    {
        if (_book == null) return;
        int next = _section.SelectedIndex + step;
        if (next >= 0 && next < _book.Sections.Count) _section.SelectedIndex = next;
    }

    private void Resize(double step)
    {
        _fontSize = Math.Clamp(_fontSize + step, 12, 48);
        foreach (var text in _texts) text.FontSize = _fontSize;
    }

    private void Shortcuts(object? sender, KeyEventArgs e)
    {
        bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (control && e.Key == Key.F) { _tabs.SelectedIndex = 1; _query.Focus(); }
        else if (control && e.Key is Key.Add or Key.OemPlus) Resize(2);
        else if (control && e.Key is Key.Subtract or Key.OemMinus) Resize(-2);
        else if (e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Left) Move(-1);
        else if (e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Right) Move(1);
        else return;
        e.Handled = true;
    }

    private string Passage(ReadingSection s) => string.Join("\n\n", Panes(s).Select(p => p.Header + "\n" + p.Text))
        + $"\n\n— {_work!.AuthorName}, {_work.Title}, {s.Label}\n\n" + _book!.SourcesText(Modes[Math.Max(0, _mode.SelectedIndex)]);

    private async Task Copy()
    {
        if (Current is not { } s || Clipboard == null) return;
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateText(Passage(s)));
        await Clipboard.SetDataAsync(data);
        _status.Text = "Αντιγράφηκε η ενότητα με την παραπομπή και τις πηγές.";
    }

    private async Task Export()
    {
        if (_work == null || _book == null) return;
        var work = _work; var book = _book;
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = work.Id + ".txt",
            DefaultExtension = "txt",
            FileTypeChoices = [FilePickerFileTypes.TextPlain]
        });
        if (file == null) return;
        try
        {
            var body = new System.Text.StringBuilder($"{work.AuthorName}\n{work.Title}\n");
            foreach (var s in book.Sections)
                body.Append('\n').Append(s.Label).Append("\n\n").Append(string.Join("\n\n", Panes(s).Select(p => p.Header + "\n" + p.Text))).Append('\n');
            body.Append('\n').Append(BookDetail.SourcesHeading).Append("\n\n").Append(book.SourcesText(Modes[Math.Max(0, _mode.SelectedIndex)]));
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(body.ToString());
            _status.Text = "Αποθηκεύτηκε: " + file.Name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _status.Text = ex.Message; }
    }

    private async Task Search()
    {
        if (_search != null) { _search.Cancel(); return; }
        var query = (_query.Text ?? "").Trim();
        bool word = _wholeWord.IsChecked == true;
        if (query.Length < 2) { _searchStatus.Text = "Γράψτε τουλάχιστον δύο χαρακτήρες."; return; }
        var cancel = _search = new CancellationTokenSource();
        _searchButton.Content = "Διακοπή";
        _hits.ItemsSource = null;
        var progress = new Progress<(int Done, int Total)>(p => _searchStatus.Text = $"Έλεγχος {p.Done:N0} / {p.Total:N0} έργων…");
        try
        {
            var result = await Task.Run(() =>
            {
                var repository = _scanRepository ??= new LibraryRepository(OverlayResources.OpenLibrary());
                return CorpusScanner15.Scan(repository, ProfilePaths.SearchIndex, query, word,
                    repository.HasInstalledEdition, _ => true, cancel.Token, progress);
            }, cancel.Token);
            _hits.ItemsSource = result.Hits;
            _searchStatus.Text = $"{result.Matches:N0} ενότητες με «{query}» · εμφανίζονται {result.Hits.Length} · διπλό κλικ για άνοιγμα"
                + (result.Failed > 0 ? $" · {result.Failed} έργα δεν διαβάστηκαν" : "");
        }
        catch (OperationCanceledException) { _searchStatus.Text = "Η αναζήτηση διακόπηκε."; }
        catch (ArgumentException) { _searchStatus.Text = "Η αναζήτηση ολόκληρης λέξης δέχεται μία λέξη."; }
        finally { _search = null; cancel.Dispose(); _searchButton.Content = "Αναζήτηση"; }
    }

    private void OpenHit()
    {
        if (_hits.SelectedItem is not CorpusScanner15.Hit hit) return;
        if (_repository.Works.FirstOrDefault(w => w.Id == hit.WorkId) is not { } work) return;
        Open(work, hit.SectionRef);
        _tabs.SelectedIndex = 0;
    }

    private (string Heading, string Text)[] Pages(BookDetail book)
    {
        var blocks = new List<(string, string)>();
        foreach (var s in book.Sections)
            foreach (var (header, text) in Panes(s)) blocks.Add((s.Label + " · " + header, text));
        blocks.Add((BookDetail.SourcesHeading, book.SourcesText(Modes[Math.Max(0, _mode.SelectedIndex)])));
        return [.. blocks];
    }

    private async Task ExportPdf()
    {
        if (_work == null || _book == null) return;
        var work = _work; var blocks = Pages(_book);
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = work.Id + ".pdf",
            DefaultExtension = "pdf",
            FileTypeChoices = [FilePickerFileTypes.Pdf]
        });
        if (file == null) return;
        try
        {
            _status.Text = "Δημιουργία PDF…";
            using var buffer = new MemoryStream();
            int pages = await Task.Run(() => PdfBook.Write(buffer, work.AuthorName, work.Title, blocks));
            await using var stream = await file.OpenWriteAsync();
            buffer.Position = 0;
            await buffer.CopyToAsync(stream);
            _status.Text = $"Αποθηκεύτηκε: {file.Name} ({pages} σελίδες Α5)";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _status.Text = ex.Message; }
    }

    private async Task Print()
    {
        if (_work == null || _book == null) return;
        var work = _work; var blocks = Pages(_book);
        try
        {
            var printers = await Printing.Printers();
            if (printers.Length == 0) { _status.Text = "Δεν βρέθηκε εκτυπωτής στο σύστημα. Η «Εξαγωγή PDF» λειτουργεί χωρίς εκτυπωτή."; return; }
            var printer = new ComboBox { ItemsSource = printers, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            var media = new ComboBox { ItemsSource = new[] { "A5", "A4" }, SelectedIndex = 0 };
            var ok = new Button { Content = "Εκτύπωση", IsDefault = true };
            var no = new Button { Content = "Άκυρο", IsCancel = true };
            var dialog = new Window
            {
                Title = "Εκτύπωση: " + work.Title, Width = 420, SizeToContent = SizeToContent.Height, CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new StackPanel
                {
                    Margin = new Thickness(16), Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = "Εκτυπωτής" }, printer, new TextBlock { Text = "Χαρτί" }, media,
                        new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, no } }
                    }
                }
            };
            ok.Click += (_, _) => dialog.Close(true);
            no.Click += (_, _) => dialog.Close(false);
            if (!await dialog.ShowDialog<bool>(this)) return;
            var path = Path.Combine(Path.GetTempPath(), "hellenika-print-" + Guid.NewGuid().ToString("N") + ".pdf");
            try
            {
                await Task.Run(() => { using var stream = File.Create(path); PdfBook.Write(stream, work.AuthorName, work.Title, blocks); });
                // lp copies the file into the spool before it returns.
                _status.Text = "Στάλθηκε στον εκτυπωτή. " + await Printing.Print((string)printer.SelectedItem!, (string)media.SelectedItem!, path);
            }
            finally { File.Delete(path); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _status.Text = ex.Message; }
    }

    private void Report() => _status.Text = _state.SaveError;

    private void Capture(string path)
    {
        var size = new PixelSize((int)Bounds.Width, (int)Bounds.Height);
        using var bitmap = new RenderTargetBitmap(size);
        bitmap.Render(this);
        bitmap.Save(path, new PngBitmapEncoderOptions());
        Close();
    }
}
