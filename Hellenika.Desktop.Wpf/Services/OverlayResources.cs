using System.Buffers.Binary;
using System.IO;
using System.Reflection;
using System.Text;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>
/// Optional post-build read-only corpus appended to the Windows exe. A fixed-size
/// trailer permits a full offline corpus without changing the compiled program.
/// Externally appended resources override test-time or packaged fallbacks.
/// Layout: [corpus ZIP][PDF A][PDF B][lengths: 3 Int64 LE][16-byte magic].
/// </summary>
public static class OverlayResources
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("HELLENIKA-OVL1!!");
    private const int FooterSize = 40;
    private readonly record struct Layout(string Path,long CorpusOffset,long CorpusLength,long PdfALength,long PdfBLength);

    private static Layout? Find()
    {
        var path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try
        {
            using var file = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
            if(file.Length < FooterSize) return null;
            file.Seek(-FooterSize,SeekOrigin.End);
            Span<byte> tail = stackalloc byte[FooterSize];
            file.ReadExactly(tail);
            if (!tail[24..].SequenceEqual(Magic)) return null;
            long corpus = BinaryPrimitives.ReadInt64LittleEndian(tail[..8]);
            long a = BinaryPrimitives.ReadInt64LittleEndian(tail[8..16]);
            long b = BinaryPrimitives.ReadInt64LittleEndian(tail[16..24]);
            if (corpus <= 0 || a <= 0 || b < 0 || corpus > file.Length - FooterSize ||
                a > file.Length - FooterSize - corpus || b > file.Length - FooterSize - corpus - a)
                return null;
            return new Layout(path, file.Length-FooterSize-corpus-a-b, corpus,a,b);
        }
        catch(IOException) {return null;}
        catch(UnauthorizedAccessException) {return null;}
    }

    private static string DataPath(string name)=>Path.Combine(AppContext.BaseDirectory,"Data",name);
    private static Stream? OpenData(string name)=>File.Exists(DataPath(name))?new FileStream(DataPath(name),FileMode.Open,FileAccess.Read,FileShare.Read):null;
    public static bool IsOverlayAvailable => Find().HasValue;
    public static bool IsAvailable => IsOverlayAvailable || (File.Exists(DataPath("hellenika-content.zip")) && File.Exists(DataPath("Manuscripts-Volume-A.pdf")));
    public static Stream OpenLibrary()
    {
        var layout=Find();
        if(layout is { } l) return new FileSliceStream(l.Path,l.CorpusOffset,l.CorpusLength);
        if(OpenData("hellenika-content.zip") is { } sidecar)return sidecar;
        #if HELLENIKA_PRODUCTION
        throw new InvalidDataException("Missing production corpus overlay. Reinstall HELLENIKA.");
        #else
        return Assembly.GetExecutingAssembly().GetManifestResourceStream("Hellenika.Content.Zip")
            ?? throw new InvalidDataException("Δεν βρέθηκε η ενσωματωμένη βιβλιοθήκη.");
        #endif
    }
    public static Stream? OpenManuscript(bool volumeA)
    {
        var layout=Find();
        if(layout is { } l)
        {
            bool useA=volumeA || l.PdfBLength==0;
            long start=l.CorpusOffset+l.CorpusLength+(useA?0:l.PdfALength);
            return new FileSliceStream(l.Path,start,useA?l.PdfALength:l.PdfBLength);
        }
        if(OpenData(volumeA?"Manuscripts-Volume-A.pdf":"Manuscripts-Volume-B.pdf") is { } external)return external;
        if(!volumeA && OpenData("Manuscripts-Volume-A.pdf") is { } combined)return combined;
        #if HELLENIKA_PRODUCTION
        throw new InvalidDataException("Missing production manuscript data.");
        #else
        var assembly=Assembly.GetExecutingAssembly();
        return assembly.GetManifestResourceStream(volumeA?"Hellenika.Manuscripts.A":"Hellenika.Manuscripts.B")
            ?? assembly.GetManifestResourceStream("Hellenika.Manuscripts.A");
        #endif
    }

    private sealed class FileSliceStream : Stream
    {
        private readonly FileStream _file;
        private readonly long _start;
        private readonly long _length;
        private long _position;
        public FileSliceStream(string path,long offset,long length)
        {
            _file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
            _start=offset;_length=length;
            _file.Position=offset;
        }
        public override bool CanRead=>true;
        public override bool CanSeek=>true;
        public override bool CanWrite=>false;
        public override long Length=>_length;
        public override long Position {get=>_position;set=>Seek(value,SeekOrigin.Begin);}
        public override int Read(byte[] buffer,int offset,int count)
        {
            if(count<=0)return 0;
            int size=(int)Math.Min(count,_length-_position);
            if(size<=0)return 0;
            int read=_file.Read(buffer,offset,size);
            _position+=read;
            return read;
        }
        public override int Read(Span<byte> buffer)
        {
            int size=(int)Math.Min(buffer.Length,_length-_position);
            if(size<=0)return 0;
            int read=_file.Read(buffer[..size]);_position+=read;
            return read;
        }
        public override long Seek(long offset,SeekOrigin origin)
        {
            long next=origin switch{SeekOrigin.Begin=>offset,SeekOrigin.Current=>checked(_position+offset),SeekOrigin.End=>checked(_length+offset),_=>throw new ArgumentOutOfRangeException(nameof(origin))};
            if(next<0||next>_length) throw new IOException("Seek outside embedded resource bounds.");
            _file.Position=_start+next;
            return _position=next;
        }
        public override void Flush(){}
        public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        protected override void Dispose(bool disposing){if(disposing)_file.Dispose();base.Dispose(disposing);}
    }
}