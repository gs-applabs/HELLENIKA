using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Services;

// Disposable, local, corpus-only search data. Never stores notes or search queries.
// A bad or unavailable cache always falls back to the authoritative corpus.
internal sealed class App15DiskTextIndex
{
    const int MaxEntryBytes=16*1024*1024;
    const long MaxDiskBytes=128L*1024*1024;
    const int MaxFiles=2048;
    static readonly object Gate=new();
    readonly string root;
    internal App15DiskTextIndex(string root)=>this.root=root;
    string FileFor(string key)=>Path.Combine(root,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("index-v1\n"+key)))+".idx");
    // Cache locations are disposable; refuse redirected directories and entries.
    // A missing root is normal on first use. Never touch an external target's timestamps.
    private bool SafeRoot()=>!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)==0;
    private static bool SafeEntry(string path)=>!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    internal T? Read<T>(string key) where T:class
    {
        lock(Gate)
        {
            try
            {
                string path=FileFor(key);
                if(!SafeRoot()||!SafeEntry(path))return null;
                byte[] digest=new byte[32],payload;
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(input.Length<33||input.Length>MaxEntryBytes+32)return null;
                    input.ReadExactly(digest);
                    payload=new byte[(int)input.Length-32];input.ReadExactly(payload);
                }
                if(!CryptographicOperations.FixedTimeEquals(digest,SHA256.HashData(payload)))return null;
                var value=JsonSerializer.Deserialize<T>(payload);
                try{if(SafeRoot()&&SafeEntry(path))File.SetLastWriteTimeUtc(path,DateTime.UtcNow);}catch(IOException){}catch(UnauthorizedAccessException){}
                return value;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){return null;}
        }
    }
    internal void Write<T>(string key,T value)
    {
        lock(Gate)
        {
            string? temp=null;
            try
            {
                if(!SafeRoot())return;
                Directory.CreateDirectory(root);
                if(!SafeRoot())return;
                var payload=JsonSerializer.SerializeToUtf8Bytes(value);
                if(payload.Length>MaxEntryBytes)return;
                string path=FileFor(key);
                if(!SafeEntry(path))return;
                temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {output.Write(SHA256.HashData(payload));output.Write(payload);output.Flush(true);}
                if(!SafeRoot()||!SafeEntry(path))return;
                File.Move(temp,path,true);temp=null;
                var files=new DirectoryInfo(root).EnumerateFiles("*.idx").Where(f=>IsOwnedIndex(f.Name)&&(f.Attributes&FileAttributes.ReparsePoint)==0).OrderBy(f=>f.LastWriteTimeUtc).ToArray();
                long bytes=files.Sum(f=>f.Length);int count=files.Length;
                foreach(var file in files)
                {
                    if(bytes<=MaxDiskBytes&&count<=MaxFiles)break;
                    long size=file.Length;file.Delete();bytes-=size;count--;
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){}
            finally{if(temp!=null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
    }
    // Do not remove unrelated files or follow links during cache eviction.
    private static bool IsOwnedIndex(string name)=>name.Length==68&&name.EndsWith(".idx",StringComparison.OrdinalIgnoreCase)&&
        name.Take(64).All(c=>c is >= '0' and <= '9' or >= 'A' and <= 'F');
    internal static string Fingerprint(Stream input,CancellationToken token)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[128*1024];int count;
        while(true){token.ThrowIfCancellationRequested();count=input.Read(buffer,0,buffer.Length);if(count==0)break;hash.AppendData(buffer,0,count);}
        token.ThrowIfCancellationRequested();return Convert.ToHexString(hash.GetHashAndReset());
    }
}
