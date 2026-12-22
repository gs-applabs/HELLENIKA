// The parts of the shared model and repository that differ per platform:
// Windows draws artwork with WPF, Linux with Avalonia (Skia decodes WebP).
using Avalonia.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Models
{
    public sealed partial class WorkRecord
    {
        public Bitmap? CoverImage { get; set; }
    }
}

namespace Hellenika.Desktop.Wpf.Services
{
    public sealed partial class LibraryRepository
    {
        private readonly Dictionary<string, Bitmap?> _covers = new(StringComparer.OrdinalIgnoreCase);

        public Bitmap? CoverFor(WorkRecord work)
        {
            var theme = _specific.GetValueOrDefault(work.Id) ?? _themes.GetValueOrDefault(work.Id) ?? _genres.GetValueOrDefault(work.Genre) ?? "lyceum";
            var file = _editorialScenes.GetValueOrDefault(work.Id) ?? _scenes.GetValueOrDefault(theme) ?? "lyceum.jpg";
            if (_covers.TryGetValue(file, out var cached)) return cached;
            var entry = _archive.GetEntry("art/" + Path.ChangeExtension(file, ".webp")) ?? _archive.GetEntry("art/" + file);
            Bitmap? image = null;
            if (entry is { Length: > 0 and <= 16 * 1024 * 1024 })
            {
                using var stream = entry.Open();
                using var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                bytes.Position = 0;
                image = Bitmap.DecodeToWidth(bytes, 640);
            }
            if (_covers.Count >= 40) _covers.Clear();
            return _covers[file] = image;
        }
    }
}

namespace Hellenika.Desktop.Wpf
{
    // CorpusScanner15 stores its index rows under this name.
    internal static class MainWindow
    {
        internal sealed record IndexedSection15(string Ref, string Label, string Ancient, string Modern, string English);
    }
}
