using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Linux;

// Highlights, collections, reference tools, personal library, exports, printing,
// speech and themes: the Windows features over the same shared services.
internal sealed partial class ReaderWindow
{
    private static readonly string[] HighlightColors = ["#F7E39C", "#BFE3B4", "#BBDCF5", "#F3C2D6"];
    private static readonly string[] Themes = ["Θέμα συστήματος", "Φωτεινό", "Σκοτεινό", "Περγαμηνή", "Υψηλή αντίθεση"];

    private readonly ComboBox _highlightColor = new() { ItemsSource = new[] { "Κίτρινο", "Πράσινο", "Γαλάζιο", "Ροζ" }, SelectedIndex = 0 };
    private readonly ListBox _personal = new();
    private readonly ComboBox _collection = new() { Width = 220 };
    private readonly ListBox _concordance = new();
    private Process? _speech;

    private static string ThemeFile => Path.Combine(ProfilePaths.Root, "linux-theme.txt");

    private ComboBox BuildThemeChooser()
    {
        var chooser = new ComboBox { ItemsSource = Themes, Width = 180 };
        int saved = 0;
        try { if (File.Exists(ThemeFile)) saved = Array.IndexOf(Themes, File.ReadAllText(ThemeFile).Trim()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        chooser.SelectionChanged += (_, _) =>
        {
            ApplyTheme(chooser.SelectedIndex);
            try { Directory.CreateDirectory(ProfilePaths.Root); File.WriteAllText(ThemeFile, Themes[chooser.SelectedIndex]); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _status.Text = ex.Message; }
        };
        chooser.SelectedIndex = Math.Max(0, saved);
        return chooser;
    }

    private void ApplyTheme(int index)
    {
        Application.Current!.RequestedThemeVariant = index switch
        {
            1 or 3 => ThemeVariant.Light,
            2 or 4 => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
        if (index == 3) Background = new SolidColorBrush(Color.Parse("#F4E9CF"));
        else if (index == 4) Background = Brushes.Black;
        else ClearValue(BackgroundProperty);
    }

    private void ToggleFocus()
    {
        var root = (Grid)Content!;
        bool hide = root.Children[0].IsVisible;
        root.Children[0].IsVisible = root.Children[1].IsVisible = !hide;
        root.ColumnDefinitions[0].Width = new GridLength(hide ? 0 : 300);
        root.ColumnDefinitions[1].Width = new GridLength(hide ? 0 : 4);
    }

    // ----- Highlights -----

    private void ShowText(SelectableTextBlock block, ReadingSection section, string language, string text)
    {
        block.SelectionStart = block.SelectionEnd = 0;
        block.Inlines?.Clear();
        var marks = _work == null || language.Length == 0 ? [] : _state.HighlightsFor(_work.Id, section.Ref)
            .Where(h => h.Language == language && AnnotationText.Valid(h, text)).OrderBy(h => h.Start).ToArray();
        if (marks.Length == 0) { block.Text = text; return; }
        block.Text = null;
        int at = 0;
        foreach (var mark in marks)
        {
            if (mark.Start < at) continue;
            if (mark.Start > at) block.Inlines!.Add(new Run(text[at..mark.Start]));
            var color = Color.TryParse(mark.Color, out var parsed) ? parsed : Color.Parse(HighlightColors[0]);
            block.Inlines!.Add(new Run(text.Substring(mark.Start, mark.Length)) { Background = new SolidColorBrush(color), Foreground = Brushes.Black });
            at = mark.Start + mark.Length;
        }
        if (at < text.Length) block.Inlines!.Add(new Run(text[at..]));
    }

    private void AddHighlight()
    {
        if (_work == null || Current is not { } section) return;
        for (int i = 0; i < 3; i++)
        {
            string language = _paneLanguages[i];
            int start = Math.Min(_texts[i].SelectionStart, _texts[i].SelectionEnd);
            int end = Math.Max(_texts[i].SelectionStart, _texts[i].SelectionEnd);
            if (!_panes[i].IsVisible || language.Length == 0 || end <= start) continue;
            string text = language switch { "grc" => section.Ancient, "el" => section.Modern, _ => section.English };
            if (end > text.Length) continue;
            _state.AddHighlight(new(Guid.NewGuid().ToString("N"), _work.Id, section.Ref, language, start, end - start,
                text[start..end], HighlightColors[Math.Max(0, _highlightColor.SelectedIndex)], AnnotationText.Fingerprint(text)));
            Render();
            RefreshPersonal();
            _status.Text = _state.SaveError.Length > 0 ? _state.SaveError : "Προστέθηκε επισήμανση.";
            return;
        }
        _status.Text = "Επιλέξτε πρώτα κείμενο σε μία στήλη.";
    }

    // ----- Speech -----

    private void ToggleSpeech()
    {
        if (_speech is { HasExited: false }) { StopSpeech(); return; }
        if (Current is not { } section) return;
        bool english = _paneLanguages[0] == "en" || _mode.SelectedIndex == 4;
        string text = english ? section.English : section.Modern.Length > 0 ? section.Modern : section.Ancient;
        if (text.Length == 0) return;
        try
        {
            var start = new ProcessStartInfo("spd-say");
            foreach (var argument in new[] { "-l", english ? "en" : "el", "-w", "--", text }) start.ArgumentList.Add(argument);
            _speech = Process.Start(start);
            _status.Text = "Εκφώνηση με τη φωνή του συστήματος · πατήστε ξανά για διακοπή.";
        }
        catch (System.ComponentModel.Win32Exception) { _status.Text = "Δεν βρέθηκε η εκφώνηση του συστήματος (πακέτο speech-dispatcher)."; }
    }

    private void StopSpeech()
    {
        if (_speech == null) return;
        try
        {
            if (!_speech.HasExited)
            {
                using var cancel = Process.Start(new ProcessStartInfo("spd-say") { ArgumentList = { "-C" } });
                _speech.Kill();
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        _speech.Dispose();
        _speech = null;
    }

    // ----- Study tab: glossary, concordance, chronology, personal library, collections -----

    private Control BuildStudy() => new TabControl
    {
        ItemsSource = new[]
        {
            new TabItem { Header = "Γλωσσάρι", Content = BuildGlossary() },
            new TabItem { Header = "Συμφραστικός πίνακας", Content = BuildConcordance() },
            new TabItem { Header = "Χρονολόγιο", Content = BuildChronology() },
            new TabItem { Header = "Προσωπική βιβλιοθήκη", Content = BuildPersonal() }
        }
    };

    private static Control Page(Control top, Control body)
    {
        var page = new DockPanel { Margin = new Thickness(12) };
        DockPanel.SetDock(top, Dock.Top);
        page.Children.Add(top);
        page.Children.Add(body);
        return page;
    }

    private Control BuildGlossary()
    {
        var query = new TextBox { PlaceholderText = "Αρχαίος όρος ή σημασία" };
        var list = new ListBox
        {
            ItemTemplate = new FuncDataTemplate<GlossaryEntry>((e, _) => new TextBlock { Text = e == null ? "" : e.Term + " — " + e.Meaning, TextWrapping = TextWrapping.Wrap }),
            ItemsSource = ReferenceTools.Glossary
        };
        query.TextChanged += (_, _) => list.ItemsSource = ReferenceTools.Lookup(query.Text ?? "").ToArray();
        return Page(new StackPanel { Children = { new TextBlock { Text = "Εισαγωγικό γλωσσάρι ανάγνωσης, όχι πλήρες λεξικό.", Opacity = .7 }, query } }, list);
    }

    private Control BuildConcordance()
    {
        var query = new TextBox { PlaceholderText = "Αρχαία λέξη στο ανοιχτό έργο, έπειτα Enter" };
        var status = new TextBlock { Opacity = .75 };
        _concordance.ItemTemplate = new FuncDataTemplate<ConcordanceHit>((h, _) => new TextBlock { Text = h?.Caption ?? "", TextWrapping = TextWrapping.Wrap });
        query.KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Enter || _book == null) return;
            var result = ReferenceTools.Scan(_book, query.Text ?? "");
            _concordance.ItemsSource = result.Hits;
            status.Text = $"{result.Occurrences:N0} εμφανίσεις σε {result.Sections:N0} ενότητες";
        };
        _concordance.DoubleTapped += (_, _) =>
        {
            if (_concordance.SelectedItem is not ConcordanceHit hit || _book == null || hit.Index >= _book.Sections.Count) return;
            _section.SelectedIndex = hit.Index;
            _tabs.SelectedIndex = 0;
        };
        return Page(new StackPanel { Spacing = 6, Children = { query, status } }, _concordance);
    }

    private Control BuildChronology()
    {
        var names = _repository.Works.GroupBy(w => w.AuthorId).ToDictionary(g => g.Key, g => g.First().AuthorName);
        var rows = ReferenceTools.Chronology.OrderBy(p => p.Start)
            .Select(p => $"{p.Dates} · {names.GetValueOrDefault(p.Id, p.Id)} · {p.Note}").ToArray();
        return Page(new TextBlock { Text = $"Τεκμηριωμένες περίοδοι για {rows.Length} από {names.Count} συγγραφείς. Πηγή: {AuthorPeriod.Source}", TextWrapping = TextWrapping.Wrap, Opacity = .75 },
            new ListBox { ItemsSource = rows });
    }

    private sealed record PersonalRow(string Caption, string Work, string Section, ReadingHighlight? Highlight);

    private Control BuildPersonal()
    {
        _personal.ItemTemplate = new FuncDataTemplate<PersonalRow>((r, _) => new TextBlock { Text = r?.Caption ?? "", TextWrapping = TextWrapping.Wrap });
        var open = new Button { Content = "Άνοιγμα" };
        var remove = new Button { Content = "Αφαίρεση επισήμανσης" };
        var backup = new Button { Content = "Αντίγραφο ασφαλείας…" };
        var restore = new Button { Content = "Ανάκτηση αντιγράφου…" };
        var name = new TextBox { PlaceholderText = "Όνομα νέας συλλογής", Width = 220 };
        var create = new Button { Content = "Νέα συλλογή" };
        var toggle = new Button { Content = "Προσθήκη/αφαίρεση έργου" };
        var delete = new Button { Content = "Διαγραφή συλλογής" };
        var refresh = new Button { Content = "Ανανέωση" };

        open.Click += (_, _) => OpenPersonal();
        _personal.DoubleTapped += (_, _) => OpenPersonal();
        refresh.Click += (_, _) => RefreshPersonal();
        remove.Click += (_, _) =>
        {
            if (_personal.SelectedItem is not PersonalRow { Highlight: { } mark }) return;
            _state.RemoveHighlight(mark.Id);
            Render();
            RefreshPersonal();
        };
        create.Click += (_, _) =>
        {
            if (!_state.CreateCollection(name.Text ?? "")) { _status.Text = "Δώστε ένα νέο όνομα συλλογής."; return; }
            RefreshScopes();
            _collection.SelectedItem = _state.CollectionNames.FirstOrDefault(n => n.Equals((name.Text ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            name.Text = "";
        };
        toggle.Click += (_, _) =>
        {
            if (_work == null || _collection.SelectedItem is not string selected || !_state.ToggleCollectionWork(selected, _work.Id)) return;
            _status.Text = (_state.CollectionContains(selected, _work.Id) ? "Προστέθηκε στη συλλογή " : "Αφαιρέθηκε από τη συλλογή ") + selected + ".";
            Filter();
        };
        delete.Click += async (_, _) =>
        {
            if (_collection.SelectedItem is not string selected || !await Confirm("Διαγραφή της συλλογής «" + selected + "»; Τα έργα δεν διαγράφονται.")) return;
            _state.DeleteCollection(selected);
            RefreshScopes();
            Filter();
        };
        backup.Click += async (_, _) =>
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = "hellenika-profile.json", DefaultExtension = "json" });
            if (file?.TryGetLocalPath() is not { } path) return;
            try { _state.ExportSnapshot(path); _status.Text = "Αποθηκεύτηκε αντίγραφο: " + file.Name; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _status.Text = ex.Message; }
        };
        restore.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
            try
            {
                SaveNote();
                var (added, conflicts, saved) = _state.MergeSnapshot(path);
                _status.Text = $"Προστέθηκαν {added} εγγραφές· {conflicts} υπάρχουσες δεν άλλαξαν." + (saved ? "" : " " + _state.SaveError);
                RefreshScopes(); Render(); RefreshPersonal();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException) { _status.Text = ex.Message; }
        };

        var bar = new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Margin = new Thickness(0, 0, 0, 8) };
        bar.Children.AddRange([open, remove, refresh, _highlightColor, backup, restore, name, create, _collection, toggle, delete]);
        RefreshPersonal();
        return Page(bar, _personal);
    }

    private void RefreshPersonal()
    {
        var works = _repository.Works.GroupBy(w => w.Id).ToDictionary(g => g.Key, g => g.First());
        _personal.ItemsSource = _state.PersonalReferences15().Select(p =>
            new PersonalRow($"{p.Kind} · {(works.TryGetValue(p.Work, out var w) ? w.AuthorName + " · " + w.Title : p.Work)}"
                + (p.Section.Length > 0 ? " · " + p.Section : "") + (p.Highlight != null ? " · «" + p.Highlight.Quote + "»" : ""),
                p.Work, p.Section, p.Highlight)).ToArray();
    }

    private void OpenPersonal()
    {
        if (_personal.SelectedItem is not PersonalRow row) return;
        if (_repository.Works.FirstOrDefault(w => w.Id == row.Work) is not { } work) { _status.Text = "Το έργο δεν υπάρχει στον κατάλογο."; return; }
        Open(work, row.Section.Length > 0 ? row.Section : null);
        _tabs.SelectedIndex = 0;
    }

    private void RefreshScopes()
    {
        var selected = _scope.SelectedItem as string;
        var items = Scopes.Concat(_state.CollectionNames).ToArray();
        bool loading = _loading;
        _loading = true;
        _scope.ItemsSource = items;
        _scope.SelectedIndex = Math.Max(0, Array.IndexOf(items, selected));
        _collection.ItemsSource = _state.CollectionNames;
        _loading = loading;
    }

    private async Task<bool> Confirm(string message)
    {
        var yes = new Button { Content = "Ναι" };
        var no = new Button { Content = "Όχι", IsCancel = true };
        var dialog = Dialog("Επιβεβαίωση", new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }, yes, no);
        yes.Click += (_, _) => dialog.Close(true);
        no.Click += (_, _) => dialog.Close(false);
        return await dialog.ShowDialog<bool>(this);
    }

    private static Window Dialog(string title, Control content, params Control[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.AddRange(buttons);
        return new Window
        {
            Title = title, Width = 460, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel { Margin = new Thickness(16), Spacing = 12, Children = { content, row } }
        };
    }

    // ----- Export and print -----

    private string? EditionMode()
    {
        var mode = Modes[Math.Max(0, _mode.SelectedIndex)];
        if (mode != "Τρεις γλώσσες") return mode;
        _status.Text = "Η εξαγωγή και η εκτύπωση Α5 γίνονται σε μία γλώσσα ή σε αντιπαραβολή δύο. Αλλάξτε προβολή.";
        return null;
    }

    private async Task Export()
    {
        if (_work == null || _book == null || EditionMode() is not { } mode) return;
        var work = _work; var book = _book;
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = work.Id + ".pdf",
            DefaultExtension = "pdf",
            FileTypeChoices =
            [
                FilePickerFileTypes.Pdf,
                new FilePickerFileType("EPUB") { Patterns = ["*.epub"] },
                new FilePickerFileType("Word (.docx)") { Patterns = ["*.docx"] },
                new FilePickerFileType("HTML") { Patterns = ["*.html"] },
                FilePickerFileTypes.TextPlain
            ]
        });
        if (file?.TryGetLocalPath() is not { } path) return;
        try
        {
            _status.Text = "Εξαγωγή…";
            await Task.Run(() => ReadingExportService.Save(work, book, mode, path));
            _status.Text = "Αποθηκεύτηκε: " + file.Name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) { _status.Text = ex.Message; }
    }

    private async Task Print()
    {
        if (_work == null || _book == null || EditionMode() is not { } mode) return;
        var work = _work; var book = _book;
        try
        {
            var (printers, standard) = await Printing.Printers();
            var printer = new ComboBox { ItemsSource = printers, HorizontalAlignment = HorizontalAlignment.Stretch };
            printer.SelectedItem = standard.Length > 0 ? standard : printers.FirstOrDefault();
            var reload = new Button { Content = "Ανανέωση εκτυπωτών" };
            var paper = new ComboBox { ItemsSource = new[] { "A5", "A4" }, SelectedIndex = 0 };
            var orientation = new ComboBox { ItemsSource = new[] { "Κατακόρυφα", "Οριζόντια" }, SelectedIndex = 0 };
            var margin = new NumericUpDown { Minimum = 8, Maximum = 35, Value = 17, Increment = 1, FormatString = "0 mm" };
            var copies = new NumericUpDown { Minimum = 1, Maximum = 99, Value = 1, Increment = 1, FormatString = "0" };
            var range = new TextBox { PlaceholderText = "Όλες (π.χ. 1-4,7)" };
            var preview = new Button { Content = "Προεπισκόπηση" };
            var ok = new Button { Content = "Εκτύπωση", IsDefault = true, IsEnabled = printers.Length > 0 };
            var no = new Button { Content = "Άκυρο", IsCancel = true };
            var note = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = .75, Text = printers.Length > 0 ? "" : "Δεν βρέθηκε εκτυπωτής. Η προεπισκόπηση και η εξαγωγή PDF λειτουργούν χωρίς εκτυπωτή." };
            var form = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "Εκτυπωτής" }, printer, reload,
                    new TextBlock { Text = "Χαρτί και προσανατολισμός" },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { paper, orientation } },
                    new TextBlock { Text = "Περιθώρια" }, margin,
                    new TextBlock { Text = "Αντίτυπα" }, copies,
                    new TextBlock { Text = "Σελίδες" }, range, note
                }
            };
            var dialog = Dialog("Εκτύπωση: " + work.Title, form, preview, ok, no);

            async Task<string> Compose()
            {
                var layout = PageLayout.Create((string)paper.SelectedItem!, orientation.SelectedIndex == 1, (float)(margin.Value ?? 17));
                var path = Path.Combine(Path.GetTempPath(), "hellenika-print-" + Guid.NewGuid().ToString("N") + ".pdf");
                int pages = await Task.Run(() => { using var stream = File.Create(path); return ReadingExportService.WritePdf(stream, work, book, mode, layout); });
                note.Text = $"{pages:N0} σελίδες";
                return path;
            }
            reload.Click += async (_, _) =>
            {
                try
                {
                    var (found, preferred) = await Printing.Printers();
                    printer.ItemsSource = found;
                    printer.SelectedItem = preferred.Length > 0 ? preferred : found.FirstOrDefault();
                    ok.IsEnabled = found.Length > 0;
                }
                catch (IOException ex) { note.Text = ex.Message; }
            };
            preview.Click += async (_, _) =>
            {
                // The preview is the exact file that would be sent, in the system viewer.
                try { using var viewer = Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { await Compose() } }); }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { note.Text = ex.Message; }
            };
            ok.Click += (_, _) =>
            {
                if (!Printing.ValidRange((range.Text ?? "").Replace(" ", ""))) { note.Text = "Γράψτε σελίδες όπως 1-4,7."; return; }
                dialog.Close(true);
            };
            no.Click += (_, _) => dialog.Close(false);
            if (!await dialog.ShowDialog<bool>(this) || printer.SelectedItem is not string selected) return;

            var file = await Compose();
            try
            {
                // lp copies the file into the spool before it returns.
                var request = await Printing.Print(selected, (string)paper.SelectedItem!, orientation.SelectedIndex == 1,
                    (int)(copies.Value ?? 1), (range.Text ?? "").Replace(" ", ""), file);
                _status.Text = "Στάλθηκε στην ουρά του «" + selected + "». Η έξοδος σε χαρτί δεν επιβεβαιώνεται από την εφαρμογή.";
                if (request.Length > 0 && !await Confirm("Η εργασία " + request + " στάλθηκε. Να παραμείνει στην ουρά;"))
                {
                    await Printing.Cancel(request);
                    _status.Text = "Η εργασία " + request + " ακυρώθηκε.";
                }
            }
            finally { File.Delete(file); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { _status.Text = ex.Message; }
    }
}
