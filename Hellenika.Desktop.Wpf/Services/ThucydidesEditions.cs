using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

internal static class ThucydidesEditions
{
    private const string Prefix="Hellenika.Editions.";
    private static readonly Lazy<Dictionary<int,string[]>> Synopses=new(() =>
    {
        using var stream=Open("thucydides.json");
        return JsonSerializer.Deserialize<Dictionary<int,string[]>>(stream) ?? throw new InvalidDataException("Missing Thucydides synopses.");
    });
    private static readonly (string Key, string Number)[] Volumes=
    [
        ("i","Α"), ("ii","Β"), ("iii","Γ"), ("iv","Δ"),
        ("v","Ε"), ("vi","ΣΤ"), ("vii","Ζ"), ("viii","Η")
    ];
    internal static int VolumeCount=>Volumes.Length;
    private static readonly Lazy<(BitmapImage Front,BitmapImage Back)>[] Artwork=Volumes
        .Select(volume=>new Lazy<(BitmapImage Front,BitmapImage Back)>(()=>ReadArt(volume.Key))).ToArray();
    internal static string VolumeName(int volume)=>"Βιβλίο "+Volumes[volume-1].Number+"΄";
    private static Stream Open(string name)=>typeof(ThucydidesEditions).Assembly.GetManifestResourceStream(Prefix+name)
        ??throw new InvalidDataException("Missing embedded edition resource: "+name);
    private static (BitmapImage,BitmapImage) ReadArt(string roman)=>
        (Decode($"thucydides-book-{roman}-cover.webp"),Decode($"thucydides-book-{roman}-back-cover.webp"));
    private static BitmapImage Decode(string name)
    {
        using var stream=Open(name);
        using var buffer=new MemoryStream();
        stream.CopyTo(buffer);
        return WebPArtwork.Decode(buffer.ToArray());
    }
    internal static (WorkRecord Work,BookDetail Detail) Create(WorkRecord work,BookDetail detail,int volume)
    {
        if (volume<1 || volume>VolumeCount) throw new ArgumentOutOfRangeException(nameof(volume));
        string prefix=volume.ToString(System.Globalization.CultureInfo.InvariantCulture)+".";
        var sections=detail.Sections.Where(section=>section.Ref.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
        var art=Artwork[volume-1].Value;
        return (new WorkRecord {
            Id=work.Id+"-"+volume,Title=work.Title+" · "+VolumeName(volume),
            AuthorId=work.AuthorId,AuthorName=work.AuthorName,Genre=work.Genre,Bundle=work.Bundle,
            SeriesSeal=work.SeriesSeal,FrontArtwork=art.Front,BackArtwork=art.Back
        },new BookDetail {
            Sections=sections,BackcoverParagraphs=Synopses.Value[volume],
            EditorialNote=detail.EditorialNote,Sources=detail.Sources
        });
    }
}
