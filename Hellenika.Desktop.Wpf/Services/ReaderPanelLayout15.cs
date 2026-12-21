namespace Hellenika.Desktop.Wpf.Services;

// Persistent user intent is separate from the temporary compact/focus layout.
internal sealed record ReaderPanelLayout15(double NavigationWidth=212,bool NavigationOpen=true,
    bool TocOpen=false,bool SideOpen=false,bool PreferSide=false)
{
    internal const double CompactWidth=1180;
    internal static double BoundNavigationWidth(double value)=>
        double.IsFinite(value)?Math.Clamp(value,150,360):212;
    internal ReaderPanelLayout15 Normalize()=>this with {NavigationWidth=BoundNavigationWidth(NavigationWidth)};
    internal (bool Toc,bool Side) VisiblePanels(double width,bool distractionFree)
    {
        if(distractionFree)return(false,false);
        if(width<CompactWidth&&TocOpen&&SideOpen)return(!PreferSide,PreferSide);
        return(TocOpen,SideOpen);
    }
    internal ReaderPanelLayout15 ApplyPreset(string preset)=>preset switch
    {
        "text"=>this with {TocOpen=false,SideOpen=false,PreferSide=false},
        "study"=>this with {TocOpen=true,SideOpen=true,PreferSide=false},
        "default"=>new(),
        _=>this
    };
    internal ReaderPanelLayout15 ToggleToc(double width)
    {
        bool open=!VisiblePanels(width,false).Toc;
        return this with {TocOpen=open,PreferSide=!open};
    }
    internal ReaderPanelLayout15 ToggleSide(double width)
    {
        bool open=!VisiblePanels(width,false).Side;
        return this with {SideOpen=open,PreferSide=open};
    }
}

// User-named snapshots of panel intent, not copies of books or personal notes.
internal sealed record NamedReaderLayout15(string Name,ReaderPanelLayout15 Layout)
{
    internal const int Maximum=24;
    internal static string? ValidName(string? name)
    {
        name=name?.Trim();
        return name is {Length:>0 and <=64}&&!name.Any(char.IsControl)?name:null;
    }
    internal static List<NamedReaderLayout15> Normalize(IEnumerable<NamedReaderLayout15>? entries)
    {
        var result=new List<NamedReaderLayout15>();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in entries??[])
        {
            if(entry==null||ValidName(entry.Name) is not string name||entry.Layout==null||
                !names.Add(name)||result.Count>=Maximum)
                throw new System.IO.InvalidDataException("Μη έγκυρες ή διπλές ονομασίες διατάξεων.");
            result.Add(new(name,entry.Layout.Normalize()));
        }
        return result;
    }
}
