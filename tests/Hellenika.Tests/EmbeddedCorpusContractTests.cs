using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hellenika.Desktop.Wpf.Services;
using Xunit;

namespace Hellenika.Tests;

/// <summary>Verify the actual compiled resources even when the synthetic corpus
/// intentionally bypasses the production overlay loader.</summary>
public sealed class EmbeddedCorpusContractTests
{
    private const string Prefix="Hellenika.Translations.";
    private static readonly System.Reflection.Assembly Assembly=typeof(TranslationDeltaOverlay).Assembly;
    private static string GitBlob(byte[] bytes)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.ASCII.GetBytes("blob "+bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\0"));
        hash.AppendData(bytes);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    private static byte[] Read(string name)
    {
        using var input=Assembly.GetManifestResourceStream(name);
        Assert.True(input!=null,"Missing embedded canonical resource: "+name);
        using var buffer=new MemoryStream();
        input!.CopyTo(buffer);
        return buffer.ToArray();
    }
    [Theory]
    [InlineData("index.json","deltas","path","")]
    [InlineData("English.index.json","packages","file","English.Packages.")]
    public void AllIndexedResourcesExistWithExactGitBlob(string indexName,string array,string field,string group)
    {
        using var doc=JsonDocument.Parse(Read(Prefix+indexName));
        var entries=doc.RootElement.GetProperty(array);
        Assert.True(entries.GetArrayLength()>0);
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in entries.EnumerateArray())
        {
            string file=Path.GetFileName(row.GetProperty(field).GetString()!)!;
            string name=Prefix+group+file;
            Assert.True(seen.Add(name),"Duplicate indexed resource: "+name);
            Assert.Equal(row.GetProperty("git_blob").GetString(),GitBlob(Read(name)));
        }
        // Every embedded English integration candidate must be active in the
        // index; do not bundle unadmitted candidate translations.
        if(group.Length>0)
            Assert.Equal(seen.OrderBy(x=>x,StringComparer.Ordinal),
                Assembly.GetManifestResourceNames().Where(n=>n.StartsWith(Prefix+group,StringComparison.Ordinal)).OrderBy(x=>x,StringComparer.Ordinal));
    }

    [Fact]
    public void RecoveryResourcesArePresentAndRequireIndependentReview()
    {
        using var index=JsonDocument.Parse(Read(Prefix+"index.json"));
        string? expected=index.RootElement.GetProperty("base_corpus_sha256").GetString();
        var names=Assembly.GetManifestResourceNames().Where(n=>n.StartsWith(Prefix+"SourceRecovery.",StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(names);
        var seen=new HashSet<(string?,string?)>();
        foreach(string name in names)
        {
            using var doc=JsonDocument.Parse(Read(name));
            var root=doc.RootElement;
            Assert.Equal("HELLENIKA source recovery overlay v1",root.GetProperty("format").GetString());
            Assert.Equal(expected,root.GetProperty("base_corpus_sha256").GetString());
            Assert.Equal("AI_COLLATED_DRAFT_INDEPENDENT_REVIEW_PENDING",root.GetProperty("status").GetString());
            foreach(var row in root.GetProperty("entries").EnumerateArray())
            {
                Assert.True(seen.Add((row.GetProperty("work_id").GetString(),row.GetProperty("ref").GetString())));
                Assert.True(row.GetProperty("requires_philological_review").GetBoolean());
                string original=row.GetProperty("original_grc").GetString()!;
                Assert.Equal(row.GetProperty("source_grc_sha256").GetString(),Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(original))).ToLowerInvariant());
                Assert.NotEqual(original,row.GetProperty("restored_grc").GetString());
            }
        }
        Assert.NotEmpty(seen);
    }
}
