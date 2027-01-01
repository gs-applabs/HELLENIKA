using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

internal static class ThucydidesEditions
{
    private const string Prefix="Hellenika.Editions.";
    private static Lazy<Dictionary<int,string[]>> LoadSynopses(string series)=>new(() =>
    {
        using var stream=Open(series+".json");
        return JsonSerializer.Deserialize<Dictionary<int,string[]>>(stream) ?? throw new InvalidDataException("Missing edition synopses.");
    });
    private static readonly Lazy<Dictionary<int,string[]>> Synopses=LoadSynopses("thucydides");
    private static readonly Lazy<Dictionary<int,string[]>> HerodotusSynopses=LoadSynopses("herodotus");
    private static readonly Lazy<Dictionary<int,string[]>> AnabasisSynopses=LoadSynopses("xenophon-anabasis");
    private static readonly (string Key, string Number)[] Volumes=
    [
        ("i","Α"), ("ii","Β"), ("iii","Γ"), ("iv","Δ"),
        ("v","Ε"), ("vi","ΣΤ"), ("vii","Ζ"), ("viii","Η"), ("ix","Θ")
    ];
    internal static int VolumeCount=>Volumes.Length-1;
    internal static int CountFor(string? workId)=>workId switch
    {
        "dny-aa"=>VolumeCount,
        "elu-aa"=>Volumes.Length,
        "ezq-am"=>7,
        _=>0
    };
    private static readonly Lazy<(BitmapImage Front,BitmapImage Back)>[] Artwork=Volumes
        .Select(volume=>new Lazy<(BitmapImage Front,BitmapImage Back)>(()=>ReadArt("thucydides",volume.Key))).ToArray();
    private static readonly Lazy<(BitmapImage Front,BitmapImage Back)>[] HerodotusArtwork=Volumes
        .Select(volume=>new Lazy<(BitmapImage Front,BitmapImage Back)>(()=>ReadArt("herodotus",volume.Key))).ToArray();
    private static readonly Lazy<(BitmapImage Front,BitmapImage Back)>[] AnabasisArtwork=Volumes.Take(7)
        .Select(volume=>new Lazy<(BitmapImage Front,BitmapImage Back)>(()=>ReadArt("xenophon-anabasis",volume.Key))).ToArray();
    internal static string VolumeName(int volume)=>"Βιβλίο "+Volumes[volume-1].Number+"΄";
    private static Stream Open(string name)=>typeof(ThucydidesEditions).Assembly.GetManifestResourceStream(Prefix+name)
        ??throw new InvalidDataException("Missing embedded edition resource: "+name);
    private static (BitmapImage,BitmapImage) ReadArt(string series,string roman)=>
        (Decode($"{series}-book-{roman}-cover.webp"),Decode($"{series}-book-{roman}-back-cover.webp"));
    private static readonly Dictionary<string,Lazy<(BitmapImage Front,BitmapImage Back)>> StandaloneArtwork =
        new Dictionary<string,string>
        {
            ["ezq-af"]="xenophon-memorabilia",
            ["ezq-ad"]="xenophon-hipparchikos",
            ["ezq-ac"]="xenophon-hippike",
            ["ezq-ae"]="xenophon-poroi",
            ["ezq-ao"]="xenophon-hieron",
            ["qtk-aa"]="qtk-aa",
            ["hzi-aa"]="hzi-aa",
            ["ubo-aa"]="ubo-aa",
            ["lcw-aa"]="lcw-aa",
            ["lcw-ab"]="lcw-ab",
            ["qta-aa"]="qta-aa",
            ["ezq-ag"]="ezq-ag",
            ["ezq-ak"]="ezq-ak",
            ["ffk-ap"]="ffk-ap",
            ["ffk-am"]="ffk-am",
            ["ffk-at"]="ffk-at",
            ["ffk-ak"]="ffk-ak",
            ["ffk-ar"]="ffk-ar",
            ["ffk-bd"]="ffk-bd",
            ["ffk-bb"]="ffk-bb",
            ["ffk-ai"]="ffk-ai",
            ["ffk-bg"]="ffk-bg",
            ["ffk-bk"]="ffk-bk",
            ["ffk-bn"]="ffk-bn",
            ["ffk-al"]="ffk-al",
            ["ffk-ay"]="ffk-ay",
            ["ffk-bo"]="ffk-bo",
            ["ffk-ao"]="ffk-ao",
            ["ffk-ba"]="ffk-ba",
            ["ffk-an"]="ffk-an",
            ["ffk-aq"]="ffk-aq",
            ["ffk-ac"]="ffk-ac",
            ["ffk-ad"]="ffk-ad",
            ["ffk-ae"]="ffk-ae",
            ["ffk-af"]="ffk-af",
            ["ffk-aw"]="ffk-aw",
            ["ffk-bl"]="ffk-bl",
            ["ffk-be"]="ffk-be",
            ["ffk-aj"]="ffk-aj",
            ["ffk-bh"]="ffk-bh",
            ["ffk-ah"]="ffk-ah",
            ["ffk-aa"]="ffk-aa",
            ["ffk-ag"]="ffk-ag",
            ["ffk-bj"]="ffk-bj",
            ["ffk-bi"]="ffk-bi",
            ["ffk-ax"]="ffk-ax",
            ["ffk-bm"]="ffk-bm",
            ["ffk-bf"]="ffk-bf",
            ["ffk-bc"]="ffk-bc",
            ["ffk-as"]="ffk-as",
            ["ojw-af"]="ojw-af",
            ["ojw-ac"]="ojw-ac",
            ["jsi-aa"]="jsi-aa",
            ["jsi-ab"]="jsi-ab",
            ["iti-aa"]="iti-aa",
            ["iti-ab"]="iti-ab",
            ["fim-ab"]="fim-ab",
            ["czs-ac"]="czs-ac",
            ["dkc-aa"]="dkc-aa",
            ["bmc-aa"]="bmc-aa",
            ["big-ac"]="big-ac",
            ["qok-ac"]="qok-ac",
            ["ojw-ab"]="ojw-ab",
            ["apa-ac"]="apa-ac",
            ["pim-ab"]="pim-ab",
            ["hmg-aa"]="hmg-aa",
            ["hmg-ab"]="hmg-ab",
            ["eyc-aa"]="eyc-aa",
            ["eyc-ab"]="eyc-ab",
            ["cxk-aa"]="cxk-aa",
            ["cxk-ab"]="cxk-ab",
            ["dwa-ab"]="dwa-ab",
            ["umi-al"]="umi-al",
            ["tqa-ai"]="tqa-ai",
            ["tqa-al"]="tqa-al",
            ["fdc-aa"]="fdc-aa",
            ["kfk-aa"]="kfk-aa",
            ["ndy-aa"]="ndy-aa",
            ["bmw-ab"]="bmw-ab",
            ["rye-bl"]="rye-bl",
            ["oec-ab"]="oec-ab",
            ["vmw-am"]="vmw-am",
            ["iru-ai"]="iru-ai",
            ["ngq-ac"]="ngq-ac",
            ["vmw-ai"]="vmw-ai",
            ["vmw-av"]="vmw-av",
            ["qay-aa"]="qay-aa",
            ["mmg-ao"]="mmg-ao",
            ["oba-ac"]="oba-ac",
            ["skw-am"]="skw-am",
            ["skw-ar"]="skw-ar",
            ["skw-af"]="skw-af",
            ["skw-as"]="skw-as",
            ["skw-au"]="skw-au",
            ["kjq-aj"]="kjq-aj",
            ["kjq-ar"]="kjq-ar",
            ["iie-ac"]="iie-ac",
            ["lmm-ab"]="lmm-ab",
            ["efq-ac"]="efq-ac",
            ["tyc-ap"]="tyc-ap",
            ["ola-aa"]="ola-aa",
            ["kzk-ad"]="kzk-ad",
            ["qhw-ab"]="qhw-ab",
            ["lke-aa"]="lke-aa",
            ["tqa-ar"]="tqa-ar",
            ["tqa-ad"]="tqa-ad",
            ["apa-ab"]="apa-ab",
            ["iru-af"]="iru-af",
            ["hfs-ab"]="hfs-ab",
            ["hfs-aa"]="hfs-aa",
            ["dmk-ab"]="dmk-ab",
            ["ccg-ad"]="ccg-ad",
            ["uws-ab"]="uws-ab",
            ["cqw-ab"]="cqw-ab",
            ["iru-al"]="iru-al",
            ["rye-bk"]="rye-bk",
            ["kms-aa"]="kms-aa",
            ["ccg-ag"]="ccg-ag",
            ["tba-aa"]="tba-aa",
            ["kge-ab"]="kge-ab",
            ["eoc-ab"]="eoc-ab",
            ["ojw-ad"]="ojw-ad",
            ["epq-aa"]="epq-aa",
            ["tqa-ah"]="tqa-ah",
            ["jre-ad"]="jre-ad",
            ["uhs-ap"]="uhs-ap",
            ["skw-aa"]="skw-aa",
            ["tqa-an"]="tqa-an",
            ["qvi-ab"]="qvi-ab",
            ["rda-ac"]="rda-ac",
            ["skw-aj"]="skw-aj",
            ["mmg-bk"]="mmg-bk",
            ["kzk-ae"]="kzk-ae",
            ["bcm-ab"]="bcm-ab",
            ["cqw-aa"]="cqw-aa",
            ["oqa-aa"]="oqa-aa",
            ["aqo-aa"]="aqo-aa",
            ["rhq-ad"]="rhq-ad",
            ["kfu-ae"]="kfu-ae",
            ["umi-ag"]="umi-ag",
            ["qvi-ac"]="qvi-ac",
            ["pqy-ac"]="pqy-ac",
            ["udm-an"]="udm-an",
            ["otc-aa"]="otc-aa",
            ["cui-ab"]="cui-ab",
            ["mmg-bg"]="mmg-bg",
            ["jre-af"]="jre-af",
            ["vmw-ak"]="vmw-ak",
            ["pmi-ac"]="pmi-ac",
            ["jho-ae"]="jho-ae",
            ["uws-ac"]="uws-ac",
            ["eyw-aa"]="eyw-aa",
            ["mlw-ac"]="mlw-ac",
            ["fcs-ac"]="fcs-ac",
            ["hps-ad"]="hps-ad",
            ["hps-af"]="hps-af",
            ["hps-aq"]="hps-aq",
            ["gdg-aa"]="gdg-aa",
            ["equ-aa"]="equ-aa",
            ["rrg-be"]="rrg-be",
            ["ccg-aa"]="ccg-aa",
            ["eni-ab"]="eni-ab",
            ["hik-aa"]="hik-aa",
            ["nhu-aa"]="nhu-aa",
            ["mmg-bc"]="mmg-bc",
            ["exs-aa"]="exs-aa",
            ["klo-ab"]="klo-ab",
            ["lcm-aa"]="lcm-aa",
            ["lgi-bc"]="lgi-bc",
            ["rye-bd"]="rye-bd",
            ["bta-aa"]="bta-aa",
            ["kqe-ac"]="kqe-ac",
            ["bhw-ab"]="bhw-ab",
            ["ahi-ab"]="ahi-ab",
            ["aau-af"]="aau-af",
            ["iso-ah"]="iso-ah",
            ["kjq-aa"]="kjq-aa",
            ["ixo-am"]="ixo-am",
            ["afu-aa"]="afu-aa",
            ["skw-ax"]="skw-ax",
            ["emo-aa"]="emo-aa",
            ["emo-ab"]="emo-ab",
            ["emo-ac"]="emo-ac",
            ["emo-ae"]="emo-ae",
            ["emo-af"]="emo-af",
            ["emo-aj"]="emo-aj"
        }.ToDictionary(pair=>pair.Key,pair=>new Lazy<(BitmapImage,BitmapImage)>(()=>
        {
            string stem=pair.Value;
            return (Decode(stem+"-cover.webp"),Decode(stem+"-back-cover.webp"));
        }),StringComparer.Ordinal);

    internal static (BitmapImage? Front,BitmapImage? Back) StandaloneArt(string id)
        => StandaloneArtwork.TryGetValue(id,out var artwork)?artwork.Value:default;

    private static BitmapImage Decode(string name)
    {
        using var stream=Open(name);
        using var buffer=new MemoryStream();
        stream.CopyTo(buffer);
        return WebPArtwork.Decode(buffer.ToArray());
    }
    internal static (WorkRecord Work,BookDetail Detail) Create(WorkRecord work,BookDetail detail,int volume)
    {
        if (volume<1 || volume>CountFor(work.Id)) throw new ArgumentOutOfRangeException(nameof(volume));
        string prefix=volume.ToString(System.Globalization.CultureInfo.InvariantCulture)+".";
        var sections=detail.Sections.Where(section=>section.Ref.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
        var (artwork,synopses)=work.Id switch
        {
            "elu-aa"=>(HerodotusArtwork,HerodotusSynopses),
            "ezq-am"=>(AnabasisArtwork,AnabasisSynopses),
            _=>(Artwork,Synopses)
        };
        var art=artwork[volume-1].Value;
        return (new WorkRecord {
            Id=work.Id+"-"+volume,Title=work.Title+" · "+VolumeName(volume),
            ParentCatalogueWorkId=work.ParentCatalogueWorkId??work.Id,
            AuthorId=work.AuthorId,AuthorName=work.AuthorName,Genre=work.Genre,Bundle=work.Bundle,
            SeriesSeal=work.SeriesSeal,AuthorPortrait=work.AuthorPortrait,CoverImage=work.CoverImage,
            IllustrationCaption=work.CoverImage is null?"":"ΕΙΚΟΝΟΓΡΑΦΗΣΗ ΣΥΝΟΛΙΚΟΥ ΕΡΓΟΥ",
            FrontArtwork=art.Front,BackArtwork=art.Back
        },new BookDetail {
            Sections=sections,BackcoverParagraphs=synopses.Value[volume],
            EditorialNote=detail.EditorialNote,Sources=detail.Sources
        });
    }
}
