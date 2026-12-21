using System.IO;
using System.Text;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;
using Xunit;

namespace Hellenika.Tests;

public sealed class SourceBibliography15Tests
{
    [Fact]
    public void ActualCuratedSeedsAreAvailableAndScoped()
    {
        Assert.True(SourceBibliography.WorkCount>0);
        var rows=SourceBibliography.ReferencesFor("daw-ah");
        Assert.Contains(rows,r=>r.Covers("26")&&r.Credit.Url=="https://doi.org/10.11588/diglit.53731#0031");
        Assert.DoesNotContain(rows,r=>r.Covers("not-a-real-ref"));
        Assert.Empty(SourceBibliography.ReferencesFor("not-a-real-work"));
    }

    [Fact]
    public void ExactReferenceScopeAndUnspecifiedScopeRemainDistinct()
    {
        const string json="""
        {"format":"HELLENIKA bibliography seed v1","entries":[
        {"work_id":"abc-de","url":"https://example.org/1","refs":["1","10","1"],"kind":"critical_edition"},
        {"work_id":"abc-de","url":"https://example.org/2"},
        {"work_id":"xyz-ab","url":"https://example.org/1","refs":["2"]}
        ]}
        """;
        using var stream=new MemoryStream(Encoding.UTF8.GetBytes(json));
        var rows=SourceBibliography.Parse(stream,"test.json");
        Assert.Equal(3,rows.Length);
        Assert.Equal(new[]{"1","10"},rows[0].Refs);
        Assert.True(rows[0].Covers("1"));Assert.False(rows[0].Covers("01"));
        Assert.False(rows[1].Covers("1"));Assert.False(rows[2].Covers("1"));
        Assert.Contains("test.json",rows[0].Detail);
    }

    [Theory]
    [InlineData("file:///C:/test.txt")]
    [InlineData("https://user:pass@example.org/")]
    [InlineData("javascript:alert(1)")]
    public void NonWebAndCredentialUrlsAreRejected(string url)=>
        Assert.False(SourceBibliography.IsWebAddress(url));

    [Fact]
    public void AvailabilityDoesNotInventCertification()
    {
        var text=SourceBibliography.TranslationStatus(new ReadingSection{Ancient="λόγος",Modern="λόγος",ModernDraft=true,English=""});
        Assert.Contains("πρόχειρη",text);Assert.Contains("English: μη διαθέσιμο",text);
        Assert.Contains("όχι νέα πιστοποίηση",SourceBibliography.TranslationStatus(new ReadingSection{Modern="λόγος"}));
    }
}
