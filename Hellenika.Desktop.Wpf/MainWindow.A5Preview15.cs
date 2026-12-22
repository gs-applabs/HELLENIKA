using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using Hellenika.Desktop.Wpf.Models;
using Hellenika.Desktop.Wpf.Services;
using Hellenika.Desktop.Wpf.Views;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private sealed record A5Preview15(Window Window,DocumentViewer Viewer,TextBox JumpBox,TextBlock Feedback,Action Jump);
    private A5Preview15 CreateA5Preview15(WorkRecord work,FixedDocument document,DocumentViewer viewer,string mode)
    {
        viewer.Document=document;
        System.Windows.Automation.AutomationProperties.SetName(viewer,"Σελίδες έκδοσης Α5");
        var previewPanel=new DockPanel();
        var info=new TextBlock{Text=$"Α5 · 148 × 210 mm · {mode} · {document.Pages.Count:N0} σελίδες",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12)};
        DockPanel.SetDock(info,Dock.Top);previewPanel.Children.Add(info);
        var toolbar=new WrapPanel{Margin=new Thickness(10,0,10,8),VerticalAlignment=VerticalAlignment.Center};
        int total=document.Pages.Count;
        Button NavigationButton(string caption,string motion,string geometry,Action action)
        {
            var button=new Button{Margin=new Thickness(2),Padding=new Thickness(8,5,8,5),MinHeight=32,ToolTip=caption};
            App15IconMotion.SetButtonCaption(button,caption,motion,geometry,"AccentBrush");
            System.Windows.Automation.AutomationProperties.SetName(button,caption);
            button.Click+=(_,_)=>action();toolbar.Children.Add(button);return button;
        }
        NavigationButton("Πρώτη","Previous","M5,4 V20 M19,4 L10,12 L19,20",()=>viewer.GoToPage(1));
        NavigationButton("Προηγούμενη","Previous","M15,4 L7,12 L15,20",()=>viewer.GoToPage(Math.Max(1,viewer.MasterPageNumber-1)));
        NavigationButton("Επόμενη","Next","M9,4 L17,12 L9,20",()=>viewer.GoToPage(Math.Min(total,viewer.MasterPageNumber+1)));
        NavigationButton("Τελευταία","Next","M19,4 V20 M5,4 L14,12 L5,20",()=>viewer.GoToPage(total));
        var position=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
        position.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(DocumentViewer.MasterPageNumber)){Source=viewer,StringFormat="{0} / "+total});
        System.Windows.Automation.AutomationProperties.SetName(position,"Τρέχουσα σελίδα και πλήθος σελίδων");
        toolbar.Children.Add(position);
        var jump=new TextBox{Width=64,MinHeight=32,Margin=new Thickness(2),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Αριθμός φυσικής σελίδας"};
        System.Windows.Automation.AutomationProperties.SetName(jump,"Μετάβαση σε αριθμό σελίδας");toolbar.Children.Add(jump);
        var feedback=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6,0,0,0)};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(feedback,System.Windows.Automation.AutomationLiveSetting.Polite);
        void Jump(){if(int.TryParse(jump.Text,out int p)&&p>=1&&p<=total){viewer.GoToPage(p);feedback.Text="";}else{feedback.Text=$"Επιτρεπτές σελίδες: 1–{total}";jump.Focus();}}
        NavigationButton("Μετάβαση","Next","M4,12 H20 M14,6 L20,12 L14,18",Jump);
        jump.KeyDown+=(_,key)=>{if(key.Key==Key.Enter){Jump();key.Handled=true;}};
        NavigationButton("Σμίκρυνση","Search","M5,12 H19",()=>viewer.Zoom=Math.Clamp(viewer.Zoom-10,25,300));
        NavigationButton("Μεγέθυνση","Search","M5,12 H19 M12,5 V19",()=>viewer.Zoom=Math.Clamp(viewer.Zoom+10,25,300));
        toolbar.Children.Add(feedback);
        var zoomLabel=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};
        zoomLabel.SetBinding(TextBlock.TextProperty,new Binding(nameof(DocumentViewer.Zoom)){Source=viewer,StringFormat="{0:0}%"});toolbar.Children.Add(zoomLabel);
        NavigationButton("Πλάτος σελίδας","Search","M4,5 V19 M20,5 V19 M6,12 H18",()=>viewer.FitToWidth());
        var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(8)};
        var print=new Button{Content="Εκτύπωση Α5…",Margin=new Thickness(2)};
        var close=new Button{Content="Κλείσιμο",Margin=new Thickness(2),IsCancel=true};
        footer.Children.Add(print);footer.Children.Add(close);DockPanel.SetDock(footer,Dock.Bottom);previewPanel.Children.Add(footer);
        var controls=new ScrollViewer{Content=toolbar,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=156};
        DockPanel.SetDock(controls,Dock.Top);previewPanel.Children.Add(controls);previewPanel.Children.Add(viewer);
        var window=ReferenceWindow("ΠΡΟΕΠΙΣΚΟΠΗΣΗ Α5 · "+GreekTypography.UpperTitle(work.Title),previewPanel,1020,870);
        window.MinWidth=690;window.MinHeight=520;
        close.Click+=(_,_)=>window.Close();
        string printedTitle=work.Title; // the displayed document, not another tab
        void Print()=>PrintA5Document15(window,document,printedTitle);
        print.Click+=(_,_)=>Print();
        // The native viewer toolbar and Ctrl+P must use the same validated
        // physical A5 document instead of the default unconstrained print.
        CommandManager.AddPreviewCanExecuteHandler(window,(_,args)=>{
            if(args.Command==ApplicationCommands.Print){args.CanExecute=true;args.Handled=true;}
        });
        CommandManager.AddPreviewExecutedHandler(window,(_,args)=>{
            if(args.Command==ApplicationCommands.Print){args.Handled=true;Print();}
        });
        window.PreviewKeyDown+=(_,key)=>{if(key.Key==Key.Escape){key.Handled=true;window.Close();}};
        return new(window,viewer,jump,feedback,Jump);
    }
    private void CaptureA5Preview15()
    {
        if(!ProfilePaths.IsTest||_viewModel.EditionWork is not { } work||!work.Id.StartsWith("ci-",StringComparison.Ordinal)||
           _viewModel.EditionDetail is not { } detail)
            throw new InvalidOperationException("Synthetic isolated A5 fixture required");
        var viewer=new DocumentViewer();
        var document=A5BookPrintService.Build(work,detail,"Παράλληλα · Νέα ελληνικά",p=>viewer.GoToPage(p),CurrentTypography());
        var surface=CreateA5Preview15(work,document,viewer,"Αρχαία / Νέα ελληνικά");
        if(document.Pages.Count<3)throw new InvalidOperationException("Incomplete A5 preview");
        ShowEvidenceDialog15(surface.Window,("32-a5-preview-cover.png",()=>{
            viewer.Zoom=75;
            viewer.GoToPage(1);
            surface.JumpBox.Text="0";surface.Jump();
            if(string.IsNullOrWhiteSpace(surface.Feedback.Text))throw new InvalidOperationException("A5 invalid page accepted");
            surface.JumpBox.Text="1";surface.Jump();
            if(!string.IsNullOrEmpty(surface.Feedback.Text))throw new InvalidOperationException("A5 valid page rejected");
        }),("33-a5-preview-compact.png",()=>{
            surface.Window.Width=690;surface.Window.Height=520;
            viewer.Zoom=90;
            surface.JumpBox.Text="3";surface.Jump();
            if(!string.IsNullOrEmpty(surface.Feedback.Text))throw new InvalidOperationException("A5 page 3 rejected");
        }));
        if(_specializedEvidenceFolder15 is { } folder)
            File.WriteAllText(Path.Combine(folder,"a5-preview.json"),JsonSerializer.Serialize(new{
                scope="native synthetic fixture; not production book or physical print",
                pages=document.Pages.Count,zoom=viewer.Zoom,requestedPage=3,
                finalMasterPage=viewer.MasterPageNumber
            },new JsonSerializerOptions{WriteIndented=true}));
    }
}
