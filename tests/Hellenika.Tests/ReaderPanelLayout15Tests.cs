using System.IO;
using Hellenika.Desktop.Wpf.Services;
using Xunit;

namespace Hellenika.Tests;

public sealed class ReaderPanelLayout15Tests : IDisposable
{
    private readonly string folder=Directory.CreateTempSubdirectory("HellenikaPanelTests-").FullName;
    public void Dispose()=>Directory.Delete(folder,true);

    [Fact]
    public void OldProfileKeepsOriginalDefaults()
    {
        string path=Path.Combine(folder,"reader-state.json");
        File.WriteAllText(path,"{\"LastWork\":\"\",\"Notes\":{}}");
        Assert.Equal(new ReaderPanelLayout15(),ReaderStateStore.Open(path).PanelLayout15);
    }
    [Theory]
    [InlineData(-1,150)]
    [InlineData(800,360)]
    [InlineData(double.NaN,212)]
    [InlineData(double.PositiveInfinity,212)]
    public void NavigationWidthIsBounded(double input,double expected)=>
        Assert.Equal(expected,new ReaderPanelLayout15(input).Normalize().NavigationWidth);

    [Fact]
    public void CompactPrefersLastPanelWithoutDiscardingWideIntent()
    {
        var layout=new ReaderPanelLayout15(TocOpen:true,SideOpen:true,PreferSide:true);
        Assert.Equal((true,true),layout.VisiblePanels(1600,false));
        Assert.Equal((false,true),layout.VisiblePanels(960,false));
        layout=layout.ToggleToc(960);
        Assert.Equal((true,false),layout.VisiblePanels(960,false));
        Assert.Equal((true,true),layout.VisiblePanels(1600,false));
        layout=layout.ToggleToc(960);
        Assert.Equal((false,true),layout.VisiblePanels(960,false));
    }
    [Fact]
    public void PresetsRetainNavigationAndAdaptWithoutLosingStudyIntent()
    {
        var initial=new ReaderPanelLayout15(280,false);
        var study=initial.ApplyPreset("study");
        Assert.Equal(280,study.NavigationWidth);
        Assert.False(study.NavigationOpen);
        Assert.Equal((true,true),study.VisiblePanels(1600,false));
        Assert.Equal((true,false),study.VisiblePanels(960,false));
        var text=study.ApplyPreset("text");
        Assert.Equal((false,false),text.VisiblePanels(1600,false));
        Assert.Equal(280,text.NavigationWidth);
        Assert.Equal(new ReaderPanelLayout15(),study.ApplyPreset("default"));
        Assert.Equal(study,study.ApplyPreset("unknown"));
    }
    [Fact]
    public void FocusModeDoesNotConsumePanelPreferences()
    {
        var layout=new ReaderPanelLayout15(TocOpen:true,SideOpen:true);
        Assert.Equal((false,false),layout.VisiblePanels(1600,true));
        Assert.Equal((true,true),layout.VisiblePanels(1600,false));
    }
    [Fact]
    public void PreferencesSurviveReopenWithoutOverwritingNotes()
    {
        string path=Path.Combine(folder,"reader-state.json");
        var store=ReaderStateStore.Open(path);
        Assert.True(store.SaveNote("w","1","keep"));
        var layout=new ReaderPanelLayout15(280,false,true,true,true);
        store.SetPanelLayout15(layout);
        Assert.True(store.Flush());
        var reopened=ReaderStateStore.Open(path);
        Assert.Equal(layout,reopened.PanelLayout15);
        Assert.Equal("keep",reopened.GetNote("w","1"));
    }
    [Fact]
    public void NamedLayoutsRoundTripAndRequireExplicitReplacement()
    {
        string path=Path.Combine(folder,"reader-state.json");
        var store=ReaderStateStore.Open(path);
        Assert.True(store.SaveNote("w","1","keep"));
        var layout=new ReaderPanelLayout15(280,false,true,true,true);
        Assert.True(store.StoreNamedLayout15(" Study ",layout,false));
        Assert.False(store.StoreNamedLayout15("study",new(),false));
        Assert.True(store.Flush());
        var reopened=ReaderStateStore.Open(path);
        Assert.Equal(new NamedReaderLayout15("Study",layout),Assert.Single(reopened.NamedLayouts15));
        Assert.True(reopened.StoreNamedLayout15("study",new(),true));
        Assert.True(reopened.RemoveNamedLayout15("STUDY"));
        Assert.True(reopened.Flush());
        Assert.Empty(ReaderStateStore.Open(path).NamedLayouts15);
        Assert.Equal("keep",ReaderStateStore.Open(path).GetNote("w","1"));
    }

    [Fact]
    public void NamedLayoutsBoundAndValidateNames()
    {
        var store=ReaderStateStore.Open(Path.Combine(folder,"reader-state.json"));
        Assert.False(store.StoreNamedLayout15(" ",new(),false));
        Assert.False(store.StoreNamedLayout15("a\nb",new(),false));
        Assert.False(store.StoreNamedLayout15(new string('x',65),new(),false));
        for(int i=0;i<NamedReaderLayout15.Maximum;i++)
            Assert.True(store.StoreNamedLayout15("L"+i,new(),false));
        Assert.False(store.StoreNamedLayout15("extra",new(),false));
        Assert.True(store.StoreNamedLayout15("L0",new(300),true));
    }

    [Fact]
    public void NamedLayoutBackupMergeIsAdditive()
    {
        string live=Path.Combine(folder,"live","reader-state.json");
        string source=Path.Combine(folder,"source","reader-state.json");
        var a=ReaderStateStore.Open(live);
        var b=ReaderStateStore.Open(source);
        Assert.True(a.StoreNamedLayout15("Study",new(280),false));
        Assert.True(a.SaveNote("w","1","live"));
        Assert.True(b.StoreNamedLayout15("study",new(300),false));
        Assert.True(b.StoreNamedLayout15("Other",new(250),false));
        Assert.True(b.Flush());
        var result=a.MergeSnapshot(source);
        Assert.Equal(1,result.Added);Assert.Equal(1,result.Conflicts);Assert.True(result.Saved);
        var reopened=ReaderStateStore.Open(live);
        Assert.Equal(2,reopened.NamedLayouts15.Count);
        Assert.Equal(280,reopened.NamedLayouts15.Single(x=>x.Name=="Study").Layout.NavigationWidth);
        Assert.Equal("live",reopened.GetNote("w","1"));
    }

    [Fact]
    public void ConcurrentNoteWriterIsNotOverwrittenByLayout()
    {
        string path=Path.Combine(folder,"reader-state.json");
        var first=ReaderStateStore.Open(path);
        Assert.True(first.SaveNote("w","1","original"));
        var second=ReaderStateStore.Open(path);
        Assert.True(second.SaveNote("w","1","newer"));
        first.SetPanelLayout15(new ReaderPanelLayout15(280));
        Assert.False(first.Flush());
        Assert.Equal("newer",ReaderStateStore.Open(path).GetNote("w","1"));
    }
}
