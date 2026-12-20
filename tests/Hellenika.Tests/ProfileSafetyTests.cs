using System.IO;
using System.IO.Compression;
using System.Text;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.ViewModels;
using Xunit;

namespace Hellenika.Tests;

/// <summary>Notes and reading positions must survive damaged files, failed writes and navigation.
/// Every test works in its own temporary folder, never in the real profile.</summary>
public sealed class ProfileSafetyTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "HellenikaTests-" + Guid.NewGuid().ToString("N"));
    private string State => Path.Combine(_folder, "reader-state.json");
    public ProfileSafetyTests() => Directory.CreateDirectory(_folder);
    public void Dispose()
    {
        foreach (var file in Directory.GetFiles(_folder)) File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_folder, true);
    }
    private ReaderStateStore Open() => ReaderStateStore.Open(State);
    private string[] Damaged() => Directory.GetFiles(_folder, "*.damaged-*");

    [Fact]
    public void ReferenceAuditReportsMissingAndChangedWithoutMutatingProfile()
    {
        using var repo=Library();var store=Open();
        store.SaveNote("w0","1","keep");store.SaveNote("w0","missing","orphan");
        store.ToggleBookmark("missing-work","1");
        store.AddHighlight(new("h","w0","1","grc",0,1,"α","Gold",AnnotationText.Fingerprint("old")));
        var before=File.ReadAllBytes(State);
        var result=App15ReferenceAudit.Check(store.PersonalReferences15(),repo,CancellationToken.None);
        Assert.Equal(4,result.Checked);Assert.Equal(3,result.Issues);
        Assert.Equal(before,File.ReadAllBytes(State));
        Assert.Equal("orphan",store.GetNote("w0","missing"));
    }

    [Fact]
    public void PolytonicWordIndexKeepsExactTokensNotSubstrings()
    {
        var rows=new[]{new[]{"Ἀρετή",""},new[]{"παρετή",""},new[]{"ἀρετὴ καὶ λόγος",""},new[]{"ΛΟΓΟΣ",""}};
        var index=App15WordIndex.Build(rows,CancellationToken.None);
        Assert.NotNull(index);Assert.True(App15WordIndex.Valid(index!,rows.Length));
        Assert.Equal(new[]{0,2},App15WordIndex.Candidates(index,"αρετη",rows.Length).ToArray());
        Assert.Equal(new[]{2,3},App15WordIndex.Candidates(index,"λόγος",rows.Length).ToArray());
        Assert.Equal(-1,App15WordIndex.Find("παρετή","αρετη",out _));
        Assert.Equal(0,App15WordIndex.Find("Ἀρετή","αρετη",out int length));Assert.Equal(5,length);
        Assert.False(App15WordIndex.IsWord("δύο λέξεις"));
    }

    [Fact]
    public void Utf8BomProfileAndSnapshotKeepPolytonicNotes()
    {
        File.WriteAllText(State,"{\"LastWork\":\"w\",\"Notes\":{\"w::1\":\"ἀρετή\"}}",new UTF8Encoding(true));
        var store=Open();Assert.Equal("ἀρετή",store.GetNote("w","1"));Assert.Empty(store.LoadWarning);Assert.Empty(Damaged());
        var source=Path.Combine(_folder,"bom-snapshot.json");
        File.WriteAllText(source,"{\"LastWork\":\"w\",\"Notes\":{\"w::2\":\"λόγος\"}}",new UTF8Encoding(true));
        Assert.True(store.MergeSnapshot(source).Saved);Assert.Equal("ἀρετή",Open().GetNote("w","1"));Assert.Equal("λόγος",Open().GetNote("w","2"));
    }

    [Fact]
    public void InvalidUtf8SnapshotDoesNotReplacePersonalNotes()
    {
        var store=Open();Assert.True(store.SaveNote("w","1","ἀρετή"));
        var before=File.ReadAllBytes(State);
        var source=Path.Combine(_folder,"invalid-utf8.json");
        var prefix=Encoding.UTF8.GetBytes("{\"LastWork\":\"w\",\"Notes\":{\"w::2\":\"");
        File.WriteAllBytes(source,prefix.Concat(new byte[]{0xff}).Concat(Encoding.UTF8.GetBytes("\"}}")).ToArray());
        Assert.Throws<System.Text.Json.JsonException>(()=>store.MergeSnapshot(source));
        Assert.Equal(before,File.ReadAllBytes(State));
        Assert.Equal("ἀρετή",store.GetNote("w","1"));
        Assert.Empty(store.GetNote("w","2"));
    }

    [Fact]
    public void DuplicateSnapshotKeysAreRejectedWithoutChangingNotes()
    {
        var store=Open();store.SaveNote("w","1","keep");
        var source=Path.Combine(_folder,"invalid.json");
        File.WriteAllText(source,"{\"LastWork\":\"w\",\"Notes\":{\"w::1\":\"a\",\"w::1\":\"b\"}}");
        Assert.Throws<System.Text.Json.JsonException>(()=>store.MergeSnapshot(source));
        Assert.Equal("keep",store.GetNote("w","1"));
    }

    [Fact]
    public void RankedResultsKeepLateHighScoreAndStableTies()
    {
        var top=new App15TopResults<string>(2);
        top.Add("first",1);top.Add("second",1);top.Add("late",10);top.Add("third",1);
        Assert.Equal(4L,top.Total);Assert.Equal(new[]{"late","first"},top.Ranked());
        Assert.True(App15SearchRanking.Score("αρετή",0,5,false,false,false)>App15SearchRanking.Score("παρετή",1,5,false,false,false));
    }

    [Fact]
    public void DiskIndexRejectsCorruptPayloadAndSeparatesRevisions()
    {
        var index=new App15DiskTextIndex(_folder);
        index.Write("rev1",new[]{"ἀρετή","English"});
        Assert.Equal(new[]{"ἀρετή","English"},new App15DiskTextIndex(_folder).Read<string[]>("rev1"));
        Assert.Null(index.Read<string[]>("rev2"));
        var path=Assert.Single(Directory.GetFiles(_folder,"*.idx"));
        File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-7));
        Assert.NotNull(index.Read<string[]>("rev1"));
        Assert.True(File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddDays(-1));
        var bytes=File.ReadAllBytes(path);bytes[^1]^=1;File.WriteAllBytes(path,bytes);
        Assert.Null(index.Read<string[]>("rev1"));
        index.Write("rev1",new[]{"new"});
        Assert.Equal(new[]{"new"},index.Read<string[]>("rev1"));
    }

    [Fact]
    public void AdditiveSnapshotRecoveryPreservesCurrentNotes()
    {
        var original=Open();original.SaveNote("w","1","old");original.SaveNote("w","2","recover");
        var outside=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".json");
        try
        {
            original.ExportSnapshot(outside);original.SaveNote("w","1","new");original.SaveNote("w","2","");
            var result=original.MergeSnapshot(outside);
            Assert.True(result.Saved);Assert.Equal(1,result.Conflicts);
            Assert.Equal("new",Open().GetNote("w","1"));Assert.Equal("recover",Open().GetNote("w","2"));
        }
        finally{File.Delete(outside);}
    }

    [Fact]
    public void OversizedCombinedSnapshotDoesNotMutateLiveOrDiskNotes()
    {
        var store=Open();
        var note=new string('a',9*1024*1024);
        Assert.True(store.SaveNote("w","1",note));
        var before=File.ReadAllBytes(State);
        var source=Path.Combine(_folder,"incoming.json");
        File.WriteAllText(source,System.Text.Json.JsonSerializer.Serialize(new
        {
            LastWork="w",Notes=new Dictionary<string,string>{{"w::2",note}}
        }));
        Assert.Throws<IOException>(()=>store.MergeSnapshot(source));
        Assert.Equal(note,store.GetNote("w","1"));
        Assert.Empty(store.GetNote("w","2"));
        Assert.Equal(before,File.ReadAllBytes(State));
        Assert.False(store.HasUnsavedChanges);
    }

    [Fact]
    public void ADamagedFileIsKeptAndTheBackupIsRestored()
    {
        var store = Open();
        store.SaveNote("w", "1", "first");
        store.SaveNote("w", "2", "second");
        File.WriteAllText(State, "{ not json");

        var restored = Open();

        Assert.Equal("first", restored.GetNote("w", "1"));
        Assert.NotEmpty(restored.LoadWarning);
        Assert.Equal("{ not json", File.ReadAllText(Assert.Single(Damaged())));
        Assert.True(restored.Flush());
        Assert.Equal("first", Open().GetNote("w", "1"));
    }

    [Fact]
    public void ADamagedFileWithoutBackupIsNeverOverwritten()
    {
        File.WriteAllText(State, "{\"Notes\":{\"w::1\":\"precious\"");
        var store = Open();
        store.ToggleFavorite("w");
        Assert.NotEmpty(store.LoadWarning);
        Assert.Contains("precious", File.ReadAllText(Assert.Single(Damaged())));
    }

    [Fact]
    public void AMissingFileIsRestoredFromTheBackup()
    {
        var store = Open();
        store.SaveNote("w", "1", "first");
        store.SaveNote("w", "1", "second");
        File.Delete(State);
        Assert.Equal("first", Open().GetNote("w", "1"));
    }

    [Fact]
    public void AnUnreadableFileBlocksSaving()
    {
        Open().SaveNote("w", "1", "precious");
        var before = File.ReadAllText(State);
        ReaderStateStore store;
        using (new FileStream(State, FileMode.Open, FileAccess.Read, FileShare.None)) store = Open();
        Assert.False(store.SaveNote("w", "1", "other"));
        Assert.NotEmpty(store.SaveError);
        Assert.Equal(before, File.ReadAllText(State));
    }

    [Fact]
    public void AFailedWriteIsReportedAndRetried()
    {
        var store = Open();
        Assert.True(store.SaveNote("w", "1", "a"));
        File.SetAttributes(State, FileAttributes.ReadOnly);

        Assert.False(store.SaveNote("w", "1", "b"));
        Assert.NotEmpty(store.SaveError);
        Assert.True(store.HasUnsavedChanges);

        File.SetAttributes(State, FileAttributes.Normal);
        Assert.True(store.Flush());
        Assert.Empty(store.SaveError);
        Assert.Equal("b", Open().GetNote("w", "1"));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [Fact]
    public void ATypedNoteSurvivesNavigationWithoutPressingSave()
    {
        using var repository = Library();
        var model = new MainViewModel(repository, Open());
        model.NoteText = "unsaved thought";
        model.TocSelectedIndex = 1;
        Assert.Equal("", model.NoteText);
        model.NoteText = "on the second";
        model.SelectedWork = repository.Works[1];
        Assert.Equal("", model.NoteText);

        var disk = Open();
        Assert.Equal("unsaved thought", disk.GetNote("w0", "1"));
        Assert.Equal("on the second", disk.GetNote("w0", "2"));
    }

    [Fact]
    public void AutosaveWritesTheNoteAndThePosition()
    {
        using var repository = Library();
        var model = new MainViewModel(repository, Open());
        model.TocSelectedIndex = 2;
        model.NoteText = "while typing";
        Assert.True(model.PersistState());

        var disk = Open();
        Assert.Equal("3", disk.PositionFor("w0"));
        Assert.Equal("while typing", disk.GetNote("w0", "3"));
    }

    [Fact]
    public void AFailedNoteSaveIsShownToTheReader()
    {
        using var repository = Library();
        var store = Open();
        store.SaveNote("x", "1", "creates the file");
        var model = new MainViewModel(repository, store);
        File.SetAttributes(State, FileAttributes.ReadOnly);
        model.NoteText = "cannot be written";
        model.SaveNoteCommand.Execute(null);
        Assert.Contains("ΔΕΝ", model.FindStatus);
        Assert.NotEmpty(model.StateWarning);
        Assert.False(model.PersistState());
    }

    [Fact]
    public void OnlyTheFirstReaderIsAllowedToRun()
    {
        var name = @"Local\HellenikaTests-" + Guid.NewGuid().ToString("N");
        using (var first = new SingleInstance(name))
        {
            using var second = new SingleInstance(name);
            Assert.True(first.IsFirst);
            Assert.False(second.IsFirst);
        }
        using var afterClose = new SingleInstance(name);
        Assert.True(afterClose.IsFirst);
    }

    /// <summary>Two synthetic works with three sections each.</summary>
    private static LibraryRepository Library()
    {
        var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            void Add(string name, string json)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(json);
            }
            Add("catalog.json", """{"authors":{"a":{"name":"Α"}},"works":[{"id":"w0","author":"a","title":"Α","bundle":"b"},{"id":"w1","author":"a","title":"Β","bundle":"b"}]}""");
            Add("cover-designs.json", "{}");
            Add("editions/b.json", """{"sections":[{"ref":"1","grc":"α"},{"ref":"2","grc":"β"},{"ref":"3","grc":"γ"}]}""");
        }
        memory.Position = 0;
        return new LibraryRepository(memory, includeEmbeddedTranslations: false);
    }
}
