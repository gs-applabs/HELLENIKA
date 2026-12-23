using System.IO;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

public sealed partial class LibraryRepository
{
    private readonly Dictionary<string, BitmapImage?> _artCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _artLru = new();
    private const int MaxCachedArt = 40;
    public BitmapImage? CoverFor(WorkRecord work)
    {
        work.SeriesSeal??=ImageByName(_sealFile);
        work.AuthorPortrait??=PortraitFor(work);
        bool exact=_specific.ContainsKey(work.Id);
        bool thematic=_themes.ContainsKey(work.Id)||_editorialScenes.ContainsKey(work.Id);
        work.IllustrationCaption=exact?"ΕΙΚΟΝΟΓΡΑΦΗΣΗ ΕΡΓΟΥ":thematic?"ΘΕΜΑΤΙΚΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ":"ΓΕΝΙΚΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ ΣΕΙΡΑΣ";
        var theme = _specific.GetValueOrDefault(work.Id) ?? _themes.GetValueOrDefault(work.Id) ?? _genres.GetValueOrDefault(work.Genre) ?? "lyceum";
        var file = _editorialScenes.GetValueOrDefault(work.Id) ?? _scenes.GetValueOrDefault(theme) ?? "lyceum.jpg";
        return ImageByName(file);
    }
    public BitmapImage? PortraitFor(WorkRecord work)
    {
        if(!_portraits.TryGetValue(work.AuthorId,out var file)||string.IsNullOrWhiteSpace(file)||
           string.Equals(Path.ChangeExtension(file,null),Path.ChangeExtension(_sealFile,null),StringComparison.OrdinalIgnoreCase))
            return null;
        return ImageByName(file);
    }
    private BitmapImage? ImageByName(string file)
    {
        if (_artCache.TryGetValue(file,out var cached))
        {
            _artLru.Remove(file); _artLru.AddLast(file); return cached;
        }
        // Prefer WebP siblings while preserving original source/credit references.
        var preferred="art/"+Path.ChangeExtension(file,".webp");
        var entry=_archive.GetEntry(preferred) ?? _archive.GetEntry("art/"+file);
        BitmapImage? image=null;
        if(entry!=null)
        {
            if(entry.Length<=0 || entry.Length>16*1024*1024) throw new InvalidDataException("Invalid artwork size: "+entry.FullName);
            using var stream=entry.Open(); using var bytes=new MemoryStream();stream.CopyTo(bytes);
            if(entry.FullName.EndsWith(".webp",StringComparison.OrdinalIgnoreCase))
                image=WebPArtwork.Decode(bytes.ToArray());
            else
            {
                bytes.Position=0; image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=bytes;image.DecodePixelWidth=1024;image.EndInit();image.Freeze();
            }
        }
        _artCache[file]=image;_artLru.AddLast(file);
        while(_artCache.Count>MaxCachedArt && _artLru.First is { } first)
        { _artCache.Remove(first.Value);_artLru.RemoveFirst(); }
        return image;
    }
}
