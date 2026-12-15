using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Hellenika.Desktop.Wpf.Services;

// Data stays outside the application binary and stable profile; no network request until user chooses download.
internal static class App15HistoricalLexicon
{
    internal const string Revision="1c34cdf756c63cf37db61bd366d733431dbd7aa0";
    internal const string Relative="CTS_XML_TEI/perseus/pdllex/grc/lsj/grc.lsj.perseus-eng1.xml";
    internal const string Source="https://github.com/PerseusDL/lexica/blob/"+Revision+"/"+Relative;
    internal const string Credit="H. G. Liddell, R. Scott, H. S. Jones, A Greek-English Lexicon; digitization: Perseus Digital Library (https://www.perseus.tufts.edu/), CC BY-SA 4.0 (https://creativecommons.org/licenses/by-sa/4.0/). Unmodified source file: "+Source;
    private const long Bytes=42924010;
    private const string Blob="2a45ce96571431757e6c1ff1ec28e40543d53afd";
    private static readonly SemaphoreSlim Gate=new(1,1);
    internal static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Hellenika-1.5-preview","Lexicon",Revision+".xml");
    internal static bool Available=>File.Exists(FilePath)&&new FileInfo(FilePath).Length==Bytes;
    internal sealed record Entry(string Headword,string Definition)
    {
        public string Caption=>Headword+" · "+(Definition.Length>180?Definition[..180]+"…":Definition);
    }
    internal sealed record Result(Entry[] Entries,int Total);
    private static async Task Validate(Stream stream,CancellationToken token)
    {
        stream.Position=0;
        if(stream.Length!=Bytes)throw new InvalidDataException("Μη αναμενόμενο μέγεθος λεξικού.");
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        // Git blob identity, not a standalone security signature.
        hash.AppendData(Encoding.ASCII.GetBytes("blob "+Bytes.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\0"));
        byte[] buffer=new byte[65536];int read;
        while((read=await stream.ReadAsync(buffer.AsMemory(),token))!=0)hash.AppendData(buffer,0,read);
        if(!Convert.ToHexString(hash.GetHashAndReset()).Equals(Blob,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Το αρχείο δεν αντιστοιχεί στο συγκεκριμένο Git blob του Perseus.");
        stream.Position=0;
    }
    internal static async Task InstallAsync(string? localFile,IProgress<long>? progress,CancellationToken token)
    {
        await Gate.WaitAsync(token);
        string? temporary=null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            temporary=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(8)};
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromMinutes(8));var ct=deadline.Token;
            using var response=localFile==null?await http.GetAsync("https://raw.githubusercontent.com/PerseusDL/lexica/"+Revision+"/"+Relative,HttpCompletionOption.ResponseHeadersRead,ct):null;
            response?.EnsureSuccessStatusCode();
            using(var input=localFile==null?await response!.Content.ReadAsStreamAsync(ct):File.OpenRead(localFile))
            using(var output=File.Create(temporary))
            {
                byte[] buffer=new byte[65536];int n;long total=0;
                while((n=await input.ReadAsync(buffer.AsMemory(),ct))!=0)
                {
                    total+=n;if(total>Bytes)throw new InvalidDataException("Το αρχείο υπερβαίνει το αναμενόμενο μέγεθος.");
                    await output.WriteAsync(buffer.AsMemory(0,n),ct);progress?.Report(total);
                }
            }
            using(var candidate=File.OpenRead(temporary))await Validate(candidate,ct);
            ct.ThrowIfCancellationRequested();File.Move(temporary,FilePath,true);
        }
        finally{try{if(temporary!=null&&File.Exists(temporary))File.Delete(temporary);}finally{Gate.Release();}}
    }
    internal static async Task<Result> SearchAsync(string query,CancellationToken token)
    {
        if(!Available)throw new FileNotFoundException("Δεν έχει εγκατασταθεί το λεξικό.");
        string normalized=ReferenceTools.Normalize(query);
        if(normalized.Length==0||normalized.Length>100)return new([],0);
        await Gate.WaitAsync(token);
        try
        {
            // Validate and parse the same read-only handle; do not reopen by path.
            using var stream=new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.Read);
            await Validate(stream,token);
            return await Task.Run(()=>SearchFile(stream,normalized,token),token);
        }
        finally{Gate.Release();}
    }
    private static Result SearchFile(Stream stream,string query,CancellationToken token)
    {
        var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=100_000_000,IgnoreComments=true,IgnoreProcessingInstructions=true};
        using var reader=XmlReader.Create(stream,settings);
        var exact=new List<Entry>();var prefix=new List<Entry>();int count=0;
        while(reader.Read())
        {
            token.ThrowIfCancellationRequested();
            if(reader.NodeType!=XmlNodeType.Element||reader.LocalName is not ("entry" or "entryFree"))continue;
            using var subtree=reader.ReadSubtree();
            var node=XElement.Load(subtree,LoadOptions.None);
            string head=node.Descendants().FirstOrDefault(e=>e.Name.LocalName=="orth")?.Value.Trim()??(string?)node.Attribute("key")??"";
            string key=ReferenceTools.Normalize(head);
            if(!key.StartsWith(query,StringComparison.Ordinal))continue;
            count++;
            var list=key==query?exact:prefix;
            if(list.Count>=100)continue;
            string definition=string.Join(" ",node.Value.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
            if(definition.Length>16000)definition=definition[..16000]+"…";
            list.Add(new(head,definition));
        }
        return new(exact.Concat(prefix).Take(100).ToArray(),count);
    }
}
