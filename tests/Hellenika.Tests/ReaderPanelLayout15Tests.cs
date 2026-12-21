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
