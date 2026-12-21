using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Hellenika.Desktop.Wpf.Services;

var checks=new List<string>();
void Require(bool condition,string id)
{
    if(!condition)throw new InvalidOperationException("Portable contract failed: "+id);
    checks.Add(id);
}
Require(GreekAlphabet.Key("Ἀθῆναι")=="ΑΘΗΝΑΙ","polytonic catalogue normalization");
Require(GreekAlphabet.StartsWith("Ἀθῆναι","Α"),"Greek catalogue grouping");
Require(TextSearch.Find("Ἀθῆναι","Αθηναι",0,out var length)==0&&length>0,"polytonic substring match");
Require(App15WordIndex.Find("ὁ λόγος","λογος",out length)==2&&length>0,"exact Greek token match");
Require(App15WordIndex.Find("λογογράφος","λογος",out _)==-1,"whole-token excludes substring");
var rows=new[]{new[]{"ὁ λόγος"},new[]{"Ἀθῆναι"},new[]{"ΛΟΓΟΣ λόγος"}};
var postings=App15WordIndex.Build(rows,CancellationToken.None);
Require(postings!=null&&App15WordIndex.Valid(postings,rows.Length),"valid generated postings");
Require(App15WordIndex.Candidates(postings,"λογος",rows.Length).SequenceEqual(new[]{0,2}),"exact candidate rows");
Require(App15WordIndex.Candidates(null,"λογος",rows.Length).SequenceEqual(new[]{0,1,2}),"fallback completeness");
var ranked=new App15TopResults<string>(2);
ranked.Add("first",10);ranked.Add("second",10);ranked.Add("best",20);
Require(ranked.Total==3&&ranked.Ranked().SequenceEqual(new[]{"best","first"}),"bounded ranking and ties");
var folder=Directory.CreateTempSubdirectory("hellenika-portable-");
try
{
    var index=new App15DiskTextIndex(folder.FullName);
    index.Write("first",new[]{"λόγος"});
    Require(index.Read<string[]>("first")?.SequenceEqual(new[]{"λόγος"})==true,"cache round trip");
    var first=folder.GetFiles("*.idx").Single();
    index.Write("second",new[]{"Ἀθῆναι"});
    var second=folder.GetFiles("*.idx").Single(f=>f.Name!=first.Name);
    File.Copy(first.FullName,second.FullName,true);
    Require(index.Read<string[]>("second")==null,"cache key substitution rejected");
    var bytes=File.ReadAllBytes(first.FullName);bytes[^1]^=1;File.WriteAllBytes(first.FullName,bytes);
    Require(index.Read<string[]>("first")==null,"cache payload corruption rejected");
    using var data=new MemoryStream(Encoding.UTF8.GetBytes("portable fixture"));
    using var cancel=new CancellationTokenSource();cancel.Cancel();
    bool canceled=false;
    try{App15DiskTextIndex.Fingerprint(data,cancel.Token);}catch(OperationCanceledException){canceled=true;}
    Require(canceled,"fingerprint cancellation");
}
finally{folder.Delete(true);}
var study=new ReaderPanelLayout15(280,false).ApplyPreset("study");
Require(study.VisiblePanels(1600,false)==(true,true)&&study.VisiblePanels(960,false)==(true,false),"adaptive panel intent");
Require(study.VisiblePanels(960,true)==(false,false),"transient focus");
Require(NamedReaderLayout15.ValidName(" Study ")=="Study"&&NamedReaderLayout15.ValidName("a\nb")==null,"layout name policy");
Console.WriteLine(JsonSerializer.Serialize(new {
    scope="PORTABLE SOURCE FEASIBILITY ONLY - NOT A LINUX APPLICATION",
    platform=RuntimeInformation.OSDescription,
    architecture=RuntimeInformation.ProcessArchitecture.ToString(),
    runtime=RuntimeInformation.FrameworkDescription,
    collationRevision=App15WordIndex.Revision,
    checks=checks.Count,passed=checks
},new JsonSerializerOptions{WriteIndented=true}));
