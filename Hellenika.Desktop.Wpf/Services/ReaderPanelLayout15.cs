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
