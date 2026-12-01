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
    private static readonly Lazy<(BitmapImage Front,BitmapImage Back)> BookTwo=new(()=>ReadArt("ii"));
    private static readonly Lazy<(BitmapImage Front,BitmapImage Back)> BookThree=new(()=>ReadArt("iii"));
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
        var sections=detail.Sections.Where(section=>section.Ref.StartsWith(volume+".",StringComparison.Ordinal)).ToArray();
        var art=volume==2?BookTwo.Value:BookThree.Value;
        return (new WorkRecord {
            Id=work.Id+"-"+volume,Title=work.Title+(volume==2?" · Βιβλίο Β΄":" · Βιβλίο Γ΄"),
            AuthorId=work.AuthorId,AuthorName=work.AuthorName,Genre=work.Genre,Bundle=work.Bundle,
            SeriesSeal=work.SeriesSeal,FrontArtwork=art.Front,BackArtwork=art.Back
        },new BookDetail {
            Sections=sections,BackcoverParagraphs=Synopses.Value[volume],
            EditorialNote=detail.EditorialNote,Sources=detail.Sources
        });
    }
}
