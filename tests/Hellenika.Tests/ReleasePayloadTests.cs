using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hellenika.Desktop.Wpf;
using Xunit;

namespace Hellenika.Tests;

public sealed class ReleasePayloadTests
{
    private static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    [Fact]
    public async Task ActualWindowsProcessImagePassesWithoutExecution()
    {
        string path=Environment.ProcessPath??throw new InvalidOperationException("No Windows test host path");
        using var stream=File.OpenRead(path);
        string hash=Convert.ToHexString(await SHA256.HashDataAsync(stream));
        await ReleaseUpdateWindow.VerifyInstallerPayloadAsync(stream,stream.Length,hash.ToLowerInvariant(),CancellationToken.None);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public async Task ChangedByteAndWrongLengthAreRejected()
    {
        byte[] bytes=File.ReadAllBytes(Environment.ProcessPath!);
        string hash=Digest(bytes);
        bytes[^1]^=1;
        using var stream=new MemoryStream(bytes);
        await Assert.ThrowsAsync<InvalidDataException>(()=>ReleaseUpdateWindow.VerifyInstallerPayloadAsync(stream,stream.Length,hash,CancellationToken.None));
        await Assert.ThrowsAsync<InvalidDataException>(()=>ReleaseUpdateWindow.VerifyInstallerPayloadAsync(stream,stream.Length+1,Digest(bytes),CancellationToken.None));
        await Assert.ThrowsAsync<InvalidDataException>(()=>ReleaseUpdateWindow.VerifyInstallerPayloadAsync(stream,stream.Length,"not-a-digest",CancellationToken.None));
    }

    [Fact]
    public async Task MatchingHashDoesNotMakeTextOrDllAnInstaller()
    {
        byte[] text=Encoding.UTF8.GetBytes("not a Windows executable");
        using var stream=new MemoryStream(text);
        await Assert.ThrowsAsync<InvalidDataException>(()=>ReleaseUpdateWindow.VerifyInstallerPayloadAsync(stream,stream.Length,Digest(text),CancellationToken.None));
        byte[] dll=File.ReadAllBytes(typeof(ReleaseUpdateWindow).Assembly.Location);
        using var library=new MemoryStream(dll);
        await Assert.ThrowsAsync<InvalidDataException>(()=>ReleaseUpdateWindow.VerifyInstallerPayloadAsync(library,library.Length,Digest(dll),CancellationToken.None));
    }

    [Fact]
    public async Task CancellationPreventsVerification()
    {
        using var stream=new MemoryStream([1,2,3]);
        using var cts=new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>ReleaseUpdateWindow.VerifyInstallerPayloadAsync(stream,stream.Length,new string('0',64),cts.Token));
    }

    [Theory]
    [InlineData("https://github.com/gs-applabs/HELLENIKA/releases/download/v1.5.0/file.exe",true)]
    [InlineData("https://release-assets.githubusercontent.com/file",true)]
    [InlineData("https://objects.githubusercontent.com/file",true)]
    [InlineData("http://github.com/file",false)]
    [InlineData("https://github.com:444/file",false)]
    [InlineData("https://github.com.example.org/file",false)]
    [InlineData("https://user@github.com/file",false)]
    [InlineData("file:///C:/test.exe",false)]
    [InlineData("/relative",false)]
    public void RedirectAllowlistRemainsExact(string address,bool allowed)=>
        Assert.Equal(allowed,ReleaseUpdateWindow.IsTrustedDownloadUri(new Uri(address,UriKind.RelativeOrAbsolute)));
}
