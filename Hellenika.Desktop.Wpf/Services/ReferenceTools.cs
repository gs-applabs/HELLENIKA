using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Hellenika.Desktop.Wpf.Models;

namespace Hellenika.Desktop.Wpf.Services;

public sealed record GlossaryEntry(string Term,string Meaning);
public sealed record ConcordanceHit(int Index,string Label,string Excerpt)
{
    public string Caption=>$"{Label} · {Excerpt}";
}
public sealed record AuthorPeriod(string Id,int Start,string Dates,string Note)
{
    public const string Source="Brooklyn College Library, CLAS 1110 — Greek Authors (CC BY 4.0), https://libguides.brooklyn.cuny.edu/classics1110/authors";
}
public static class ReferenceTools
{
    // Introductory editorial glossary; not a comprehensive historical or morphological lexicon.
    public static readonly GlossaryEntry[] Glossary=[
        new("οὐσία","Οντότητα ή ουσία· στο αριστοτελικό πλαίσιο, αυτό που υπάρχει καθαυτό."),
        new("δύναμις","Δυνατότητα ή ικανότητα να ενεργεί ή να υποστεί κάτι ένα ον."),
        new("ἐνέργεια","Πραγμάτωση ή ενεργός άσκηση μιας δυνατότητας."),
        new("ἐντελέχεια","Πραγμάτωση ή ολοκληρωμένη κατάσταση ενός όντος, ανάλογα με το χωρίο."),
        new("ὕλη","Το υλικό ή υπόστρωμα από το οποίο συγκροτείται κάτι."),
        new("εἶδος","Μορφή ή είδος· η σημασία εξαρτάται από το συμφραζόμενο."),
        new("τέλος","Σκοπός ή ολοκλήρωση μιας διαδικασίας."),
        new("αἰτία","Εξηγητικός λόγος, αιτία ή αρχή ενός πράγματος."),
        new("ψυχή","Αρχή της ζωής· στον Αριστοτέλη συνδέεται με τις λειτουργίες του έμβιου σώματος."),
        new("νοῦς","Νους, νοητική ικανότητα ή αρχή της νόησης."),
        new("αἴσθησις","Αισθητηριακή αντίληψη ή αντίστοιχη δύναμη."),
        new("φαντασία","Ικανότητα εμφάνισης ή διατήρησης παραστάσεων."),
        new("ἀρετή","Αριστεία ή αρετή, η καλή κατάσταση μιας ικανότητας."),
        new("εὐδαιμονία","Ευημερία ή ευδαιμονία του ανθρώπινου βίου, όχι απλώς ευχάριστο συναίσθημα."),
        new("προαίρεσις","Συνειδητή επιλογή που συνδέεται με τη βούλευση."),
        new("φρόνησις","Πρακτική σοφία ή ορθότητα κρίσης για την πράξη."),
        new("ἕξις","Σταθερή κατάσταση ή επίκτητη διάθεση."),
        new("λόγος","Λόγος, διατύπωση, λογική εξήγηση ή αναλογία, ανάλογα με τα συμφραζόμενα."),
        new("φύσις","Φύση ή εσωτερική αρχή ανάπτυξης και μεταβολής."),
        new("κίνησις","Κίνηση ή μεταβολή, ανάλογα με τη χρήση."),
        new("ἀρχή","Αρχή, αφετηρία, εξουσία ή θεμελιώδης αιτία."),
        new("ἀπόδειξις","Απόδειξη ή τεκμηρίωση ενός συμπεράσματος."),
        new("συλλογισμός","Συναγωγή συμπεράσματος από προκείμενες."),
        new("ἐπιστήμη","Γνώση ή συστηματική κατανόηση."),
        new("δόξα","Γνώμη, πεποίθηση ή φήμη, αναλόγως των συμφραζομένων."),
        new("ἀλήθεια","Αλήθεια ή συμφωνία με το πραγματικό."),
        new("δικαιοσύνη","Δικαιοσύνη, αρετή που αφορά και τις σχέσεις προς τους άλλους."),
        new("σωφροσύνη","Σωφροσύνη ή αυτοσυγκράτηση."),
        new("ἀνδρεία","Ανδρεία ή θάρρος."),
        new("φιλία","Φιλία, σχέση οικειότητας ή αμοιβαίου δεσμού."),
        new("ἡδονή","Ηδονή ή ευχαρίστηση."),
        new("πάθος","Πάθημα, συναίσθημα ή κατάσταση που υφίσταται κάποιος."),
        new("ἦθος","Χαρακτήρας ή έθος, ανάλογα με το κείμενο."),
        new("νόμος","Νόμος, κανόνας ή καθιερωμένη συνήθεια."),
        new("πόλις","Πόλη ή οργανωμένη πολιτική κοινότητα."),
        new("πολιτεία","Πολίτευμα, πολιτική οργάνωση ή ιδιότητα του πολίτη."),
        new("ῥητορική","Ρητορική, τέχνη του πειστικού λόγου."),
        new("μίμησις","Μίμηση ή αναπαράσταση."),
        new("μῦθος","Αφήγηση, μύθος ή πλοκή."),
        new("κάθαρσις","Κάθαρση ή καθαρμός· η ερμηνεία εξαρτάται από το χωρίο.")
    ];
    public static readonly AuthorPeriod[] Chronology=[
        new("abe",-800,"περ. 800–700 π.Χ.","Ενδεικτική περίοδος· όχι ασφαλείς βιογραφικές χρονολογίες."),
        new("aau",-750,"περ. 750–650 π.Χ.","Ενδεικτική περίοδος."),
        new("apu",-620,"περ. 620–570 π.Χ.","Κατά προσέγγιση."),
        new("emo",-525,"περ. 525–456 π.Χ.","Κατά προσέγγιση."),
        new("buo",-497,"περ. 497–405 π.Χ.","Κατά προσέγγιση."),
        new("elu",-484,"περ. 484–425 π.Χ.","Κατά προσέγγιση."),
        new("cbm",-480,"περ. 480–406 π.Χ.","Κατά προσέγγιση."),
        new("dny",-460,"περ. 460–400 π.Χ.","Κατά προσέγγιση."),
        new("daw",-446,"περ. 446–385 π.Χ.","Κατά προσέγγιση."),
        new("ffk",-428,"περ. 428–347 π.Χ.","Κατά προσέγγιση."),
        new("hgw",-384,"384–322 π.Χ.","Συμβατική χρονολόγηση."),
        new("hps",-342,"342–292 π.Χ.","Συμβατική χρονολόγηση.")
    ];
    public static string Normalize(string value)
    {
        var result=new StringBuilder();
        foreach(char c in value.Normalize(NormalizationForm.FormD))
            if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(c)=='ς'?'σ':char.ToLowerInvariant(c));
        return result.ToString().Normalize(NormalizationForm.FormC).Trim();
    }
    public static IEnumerable<GlossaryEntry> Lookup(string query)
    {
        string q=Normalize(query);
        if(q.Length==0)return Glossary;
        return Glossary.Where(e=>Normalize(e.Term).Contains(q,StringComparison.Ordinal)||Normalize(e.Meaning).Contains(q,StringComparison.Ordinal))
            .OrderBy(e=>Normalize(e.Term)==q?0:Normalize(e.Term).StartsWith(q,StringComparison.Ordinal)?1:2);
    }
    public sealed record ConcordanceResult(IReadOnlyList<ConcordanceHit> Hits,int Sections,int Occurrences);
    private static readonly Regex WordForm=new(@"[\p{L}\p{M}]+",RegexOptions.CultureInvariant);
    public static ConcordanceResult Scan(BookDetail book,string query,int limit=250,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        string q=Normalize(query);
        if(q.Length==0||q.Length>100||!WordForm.IsMatch(q)||WordForm.Match(q).Length!=q.Length)return new([],0,0);
        limit=Math.Clamp(limit,0,1000);
        var results=new List<ConcordanceHit>();int sections=0,occurrences=0;
        for(int i=0;i<book.Sections.Count;i++)
        {
            token.ThrowIfCancellationRequested();
            var section=book.Sections[i];int first=-1;
            foreach(Match match in WordForm.Matches(section.Ancient))
            {
                token.ThrowIfCancellationRequested();
                if(Normalize(match.Value)!=q)continue;
                occurrences++;
                if(first<0)first=match.Index;
            }
            if(first<0)continue;
            sections++;
            if(results.Count>=limit)continue;
            int start=Math.Max(0,first-45);
            int length=Math.Min(section.Ancient.Length-start,100+query.Length);
            results.Add(new(i,section.Label,section.Ancient.Substring(start,length).Replace('\n',' ')));
        }
        return new(results,sections,occurrences);
    }
    public static IReadOnlyList<ConcordanceHit> Find(BookDetail book,string query,int limit=250)
        =>Scan(book,query,limit).Hits;
}
