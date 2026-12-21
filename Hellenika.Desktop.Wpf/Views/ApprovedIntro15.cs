using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Hellenika.Desktop.Wpf;

/// <summary>Local preview intro. No network, external player, corpus access or profile writes.
/// A video is admitted only by a hash embedded in the application at build time.</summary>
internal static class ApprovedIntro15
{
    private const long MaximumBytes=256L*1024*1024;
    private static string VideoPath=>Path.Combine(AppContext.BaseDirectory,"assets","intro","hellenika-intro.mp4");
    private static string? ExpectedHash()
    {
        using var resource=typeof(ApprovedIntro15).Assembly.GetManifestResourceStream("Hellenika.Intro.ApprovedSha256");
        if(resource==null||resource.Length>128)return null;
        using var reader=new StreamReader(resource);
        string value=reader.ReadToEnd().Trim();
        return value.Length==64&&value.All(Uri.IsHexDigit)?value:null;
    }
    private static FileStream? OpenVerified()
    {
        FileStream? lease=null;
        try
        {
            string? expected=ExpectedHash();
            if(expected==null)return null;
            lease=new FileStream(VideoPath,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(lease.Length<=0||lease.Length>MaximumBytes||
               !Convert.ToHexString(SHA256.HashData(lease)).Equals(expected,StringComparison.OrdinalIgnoreCase))
            {lease.Dispose();return null;}
            lease.Position=0;
            return lease;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or CryptographicException)
        {lease?.Dispose();return null;}
    }
    internal static bool Available
    {
        get{using var lease=OpenVerified();return lease!=null;}
    }
    internal static bool Play(string language,Window? owner=null,bool automatic=false,double volume=0.65,bool muted=false)
    {
        if(automatic&&(Views.App15IconMotion.UserReduced||!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast))
            return false;
        using var lease=OpenVerified();
        if(lease==null)return false;
        bool english=language=="english",finished=false,opened=false;
        var area=SystemParameters.WorkArea;
        double width=Math.Max(300,Math.Min(1200,Math.Min(area.Width-40,(area.Height-110)*16/9)));
        var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,
            Stretch=Stretch.Uniform,Width=width,Height=width*9/16,Volume=double.IsFinite(volume)?Math.Clamp(volume,0,1):0.65,IsMuted=muted};
        var skip=new Button{Content=english?"Skip intro (Esc / Space)":"Παράλειψη εισαγωγής (Esc / Space)",IsCancel=true,Margin=new Thickness(6)};
        var mute=new CheckBox{Content=english?"Mute":"Σίγαση",IsChecked=muted,Margin=new Thickness(6),VerticalAlignment=VerticalAlignment.Center};
        mute.SetResourceReference(Control.ForegroundProperty,"ForegroundBrush");
        var level=new Slider{Minimum=0,Maximum=100,Value=media.Volume*100,Width=112,SmallChange=5,LargeChange=10,Margin=new Thickness(6),VerticalAlignment=VerticalAlignment.Center};
        System.Windows.Automation.AutomationProperties.SetName(level,english?"Intro volume":"Ένταση εισαγωγής");
        level.ValueChanged+=(_,_)=>media.Volume=level.Value/100;
        mute.Checked+=(_,_)=>media.IsMuted=true;
        mute.Unchecked+=(_,_)=>media.IsMuted=false;
        var controls=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        controls.SetResourceReference(Panel.BackgroundProperty,"PanelBrush");
        controls.Children.Add(skip);controls.Children.Add(mute);controls.Children.Add(level);
        System.Windows.Automation.AutomationProperties.SetName(media,english?"HELLENIKA introductory video":"Εισαγωγικό βίντεο HELLENIKA");
        var panel=new DockPanel{Background=Brushes.Black};
        DockPanel.SetDock(controls,Dock.Bottom);panel.Children.Add(controls);panel.Children.Add(media);
        var dialog=new Window{Title=english?"HELLENIKA · Introduction":"HELLENIKA · Εισαγωγή",Content=panel,
            SizeToContent=SizeToContent.WidthAndHeight,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner};
        if(owner!=null)dialog.Owner=owner;
        var deadline=new DispatcherTimer{Interval=TimeSpan.FromSeconds(35)};
        bool closed=false;
        void Finish(bool completed)
        {
            if(closed)return;
            finished=completed;dialog.Close();
        }
        deadline.Tick+=(_,_)=>Finish(false);
        media.MediaOpened+=(_,_)=>opened=true;
        media.MediaEnded+=(_,_)=>Finish(true);
        media.MediaFailed+=(_,_)=>Finish(false);
        skip.Click+=(_,_)=>Finish(false);
        // Space skips from the player/skip button, but remains native for the mute checkbox or volume slider.
        dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape||(e.Key==Key.Space&&(Keyboard.FocusedElement==skip||Keyboard.FocusedElement==dialog))){e.Handled=true;Finish(false);}};
        dialog.Loaded+=(_,_)=>{
            deadline.Start();
            try{media.Source=new Uri(VideoPath,UriKind.Absolute);media.Play();skip.Focus();}
            catch(Exception){Finish(false);}
        };
        dialog.Closed+=(_,_)=>{closed=true;deadline.Stop();try{media.Close();}catch(InvalidOperationException){}};
        try{dialog.ShowDialog();return opened&&finished;}
        catch(Exception ex) when(ex is InvalidOperationException or IOException or NotSupportedException)
        {deadline.Stop();try{media.Close();if(!closed)dialog.Close();}catch(InvalidOperationException){}return false;}
    }
}
