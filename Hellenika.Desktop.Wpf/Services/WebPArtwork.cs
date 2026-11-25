using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Hellenika.Desktop.Wpf.Services;

/// <summary>Decode bundled static WebP art offline, independently of the optional Windows Store codec.</summary>
internal static class WebPArtwork
{
    // Prefer the bundled native library. A resource fallback also covers
    // framework-dependent single-file publishing, where native probing may fail.
    private static readonly Lazy<IntPtr> NativeHandle = new(LoadNative);
    static WebPArtwork()
    {
        NativeLibrary.SetDllImportResolver(typeof(WebPArtwork).Assembly,
            (name, assembly, path) => name == "webp" ? NativeHandle.Value : IntPtr.Zero);
    }

    private static IntPtr LoadNative()
    {
        var assembly=typeof(WebPArtwork).Assembly;
        const string prefix="Hellenika.Native.";
        var resources=assembly.GetManifestResourceNames()
            .Where(n=>n.StartsWith(prefix,StringComparison.Ordinal)&&n.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))
            .OrderBy(n=>n,StringComparer.Ordinal).ToArray();
        if(resources.Length>0)
        {
            // Version the cache by the assembly MVID; never load unverified content.
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Hellenika","Native",assembly.ManifestModule.ModuleVersionId.ToString("N"));
            Directory.CreateDirectory(folder);
            var paths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string name in resources)
            {
                string file=name[prefix.Length..];
                if(Path.GetFileName(file)!=file)throw new InvalidDataException("Invalid native resource name.");
                using var stream=assembly.GetManifestResourceStream(name)??throw new InvalidDataException("Missing decoder resource.");
                using var buffer=new MemoryStream();stream.CopyTo(buffer);var bytes=buffer.ToArray();
                string destination=Path.Combine(folder,file);
                if(!File.Exists(destination)||!System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(destination))
                    .SequenceEqual(System.Security.Cryptography.SHA256.HashData(bytes)))
                {
                    string temporary=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                    try { File.WriteAllBytes(temporary,bytes); File.Move(temporary,destination,true); }
                    finally { if(File.Exists(temporary))File.Delete(temporary); }
                }
                paths[file]=destination;
            }
            // Some libwebp builds use a separate sharpyuv DLL. Load it first.
            foreach(string file in new[]{"libsharpyuv.dll","sharpyuv.dll"})
                if(paths.TryGetValue(file,out var dependency))NativeLibrary.Load(dependency);
            foreach(string file in new[]{"libwebp.dll","webp.dll","libwebp-7.dll"})
                if(paths.TryGetValue(file,out var decoder))return NativeLibrary.Load(decoder);
            throw new DllNotFoundException("Bundled native assets have no WebP decoder: "+string.Join(", ",paths.Keys));
        }
        // Known publish locations only; never use the current working directory.
        foreach(string relative in new[]{"webp.dll","libwebp.dll","runtimes/win-x64/native/webp.dll","runtimes/win-x64/native/libwebp.dll","x64/webp.dll"})
        {
            string candidate=Path.Combine(AppContext.BaseDirectory,relative);
            if(File.Exists(candidate)&&NativeLibrary.TryLoad(candidate,out var handle))return handle;
        }
        if(NativeLibrary.TryLoad("webp",typeof(WebPArtwork).Assembly,DllImportSearchPath.SafeDirectories,out var bundled))return bundled;
        throw new DllNotFoundException("Bundled WebP decoder unavailable. Verify the Windows x64 publish assets.");
    }

    [DllImport("webp", CallingConvention=CallingConvention.Cdecl, ExactSpelling=true)]
    private static extern int WebPGetInfo(byte[] data, UIntPtr size, out int width, out int height);

    [DllImport("webp", CallingConvention=CallingConvention.Cdecl, ExactSpelling=true)]
    private static extern IntPtr WebPDecodeBGRAInto(byte[] data, UIntPtr dataSize, [Out] byte[] output, UIntPtr outputSize, int stride);

    internal static BitmapImage Decode(byte[] data)
    {
        if(data.Length==0 || data.Length>16*1024*1024 ||
           WebPGetInfo(data,(UIntPtr)data.Length,out int width,out int height)==0 ||
           width<=0 || height<=0 || width>8192 || height>8192 || (long)width*height>16_000_000)
            throw new InvalidDataException("Invalid or oversized WebP artwork.");
        int stride=checked(width*4);
        byte[] pixels=new byte[checked(stride*height)];
        if(WebPDecodeBGRAInto(data,(UIntPtr)data.Length,pixels,(UIntPtr)pixels.Length,stride)==IntPtr.Zero)
            throw new InvalidDataException("WebP artwork could not be decoded.");
        var source=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,stride);
        // Keep existing BitmapImage model and export contracts, using RAM only.
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(source));
        using var buffer=new MemoryStream();png.Save(buffer);buffer.Position=0;
        var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
        image.StreamSource=buffer;image.DecodePixelWidth=Math.Min(width,1024);image.EndInit();image.Freeze();
        return image;
    }
}
