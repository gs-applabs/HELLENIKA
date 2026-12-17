using System.IO;
using System.Text.Json;
using Hellenika.Desktop.Wpf.Models;
namespace Hellenika.Desktop.Wpf.Services;

internal sealed record PersonalReference15(string Work,string Section,string Kind,ReadingHighlight? Highlight);
internal sealed record ReferenceIssue15(PersonalReference15 Reference,string Reason)
{
    public string Caption=>$"{Reference.Kind} · {Reference.Work} / {Reference.Section} — {Reason}";
}
internal sealed record ReferenceAudit15(int Checked,int Issues,ReferenceIssue15[] Rows);
internal static class App15ReferenceAudit
{
    internal static ReferenceAudit15 Check(IEnumerable<PersonalReference15> references,LibraryRepository repo,CancellationToken token)
    {
        var works=repo.Works.GroupBy(w=>w.Id).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.Ordinal);
        var rows=new List<ReferenceIssue15>();int checkedCount=0,issues=0;
        foreach(var group in references.GroupBy(r=>r.Work))
        {
            token.ThrowIfCancellationRequested();
            Dictionary<string,ReadingSection>? sections=null;string? reason=null;
            if(!works.TryGetValue(group.Key,out var work))reason="Λείπει ή είναι διπλό το έργο";
            else try{sections=repo.ReadBook(work).Sections.GroupBy(s=>s.Ref).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.Ordinal);}
            catch(Exception ex) when(ex is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException){reason="Το έργο δεν διαβάστηκε";}
            foreach(var r in group)
            {
                token.ThrowIfCancellationRequested();checkedCount++;string? issue=reason;
                if(issue==null)
                {
                    if(!sections!.TryGetValue(r.Section,out var section))issue="Λείπει ή είναι διπλό το χωρίο";
                    else if(r.Highlight is {} mark)
                    {
                        string? text=mark.Language switch{"grc"=>section.Ancient,"el"=>section.Modern,"en"=>section.English,_=>null};
                        if(text==null||!AnnotationText.Valid(mark,text))issue="Η επισήμανση δεν αντιστοιχεί στο τρέχον κείμενο";
                    }
                }
                if(issue!=null){issues++;if(rows.Count<500)rows.Add(new(r,issue));}
            }
        }
        return new(checkedCount,issues,rows.ToArray());
    }
}
