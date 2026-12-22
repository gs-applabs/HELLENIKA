using System.IO;
using System.Windows;
using System.Windows.Threading;
using Hellenika.Desktop.Wpf.Services;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    private string? _specializedEvidenceFolder15;

    // Normal calls still show precisely the same modal dialog. Only the isolated
    // CI smoke route sets the evidence folder and schedules its capture/close.
    private void ShowEvidenceDialog15(Window dialog,params (string File,Action? Before)[] frames)
    {
        string? folder=_specializedEvidenceFolder15;
        if(folder==null){dialog.ShowDialog();return;}
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Dialog evidence requires isolated smoke profile");
        Exception? error=null;
        bool captured=false;
        dialog.Loaded+=(_,_)=>{
            if(captured)return;
            captured=true;
            _=dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                try
                {
                    foreach(var (file,before) in frames)
                    {
                        before?.Invoke();
                        CaptureWindowVisualEvidence15(dialog,folder,file);
                        // All visible enabled action buttons must fit the
                        // actual client rectangle, not a cropped child image.
                        if(dialog.Content is FrameworkElement root)
                        {
                            IEnumerable<System.Windows.Controls.Button> Buttons(DependencyObject node)
                            {
                                if(node is System.Windows.Controls.Button b)yield return b;
                                int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
                                for(int i=0;i<count;i++)
                                    foreach(var child in Buttons(System.Windows.Media.VisualTreeHelper.GetChild(node,i)))yield return child;
                            }
                            foreach(var b in Buttons(root).Where(b=>b.IsVisible&&b.IsEnabled&&b.Content is string title&&title=="Κλείσιμο"))
                            {
                                var rect=b.TransformToAncestor(root).TransformBounds(new Rect(0,0,b.ActualWidth,b.ActualHeight));
                                if(rect.Left< -1||rect.Top< -1||rect.Right>root.ActualWidth+1||rect.Bottom>root.ActualHeight+1)
                                    throw new InvalidOperationException("Close action outside native dialog client: "+file);
                            }
                        }
                    }
                }
                catch(Exception ex){error=ex;}
                finally{dialog.Close();}
            }));
        };
        dialog.ShowDialog();
        if(error!=null)throw new InvalidOperationException("Native dialog evidence failed",error);
        if(!captured||frames.Any(f=>!File.Exists(Path.Combine(folder,f.File))))
            throw new InvalidOperationException("Native dialog evidence missing");
    }

    internal void CaptureSpecializedDialogs15(string folder)
    {
        if(!ProfilePaths.IsTest)throw new InvalidOperationException("Isolated smoke profile required");
        if(_viewModel.CurrentSection==null)throw new InvalidOperationException("Smoke reader has no section");
        const string fixtureName="CI fixture — Μελέτη";
        if(!_viewModel.StoreNamedLayout15(fixtureName,new ReaderPanelLayout15(260,true,true,true),false))
            throw new InvalidOperationException("Cannot create isolated layout fixture");
        _specializedEvidenceFolder15=folder;
        try
        {
            PassageEvidence15_OnClick(this,new RoutedEventArgs());
            NamedLayouts15_OnClick(this,new RoutedEventArgs());
            CaptureCorpusResults15();
            if(_viewModel.SelectedWork is not { } work||!work.Id.StartsWith("ci-",StringComparison.Ordinal))
                throw new InvalidOperationException("Synthetic specialist fixture required");
            ShowAuthorDetails15(work.AuthorId);
            string oldNote=_viewModel.NoteText;
            try
            {
                _viewModel.NoteText="CI — Συνθετική σημείωση για έλεγχο διάταξης, όχι πραγματικό χωρίο.";
                _viewModel.SaveNoteCommand.Execute(null);
                if(!_viewModel.PersonalLibraryRows().Any(r=>r.WorkId==work.Id&&r.Kind=="Σημείωση"))
                    throw new InvalidOperationException("Personal fixture note not saved");
                PersonalLibrary15_OnClick(this,new RoutedEventArgs());
            }
            finally
            {
                _viewModel.NoteText=oldNote;
                _viewModel.SaveNoteCommand.Execute(null);
            }
            WorkDetails15_OnClick(this,new RoutedEventArgs());
            ParagraphComparison_OnClick(this,new RoutedEventArgs());
            KeyboardHelp15_OnClick(this,new RoutedEventArgs());
            CaptureA5Preview15();
            string oldFind=_viewModel.FindText;
            try
            {
                _viewModel.FindText="δοκιμή";
                if(_viewModel.FindAllInWork(_viewModel.FindText).Count==0)throw new InvalidOperationException("In-work fixture search missing");
                FindAll15_OnClick(this,new RoutedEventArgs());
            }
            finally{_viewModel.FindText=oldFind;}
            RecentWorks15_OnClick(this,new RoutedEventArgs());
            const string collection="CI — Συνθετική συλλογή";
            if(!_viewModel.CreateCollection(collection))throw new InvalidOperationException("Collection fixture creation failed");
            try
            {
                if(!_viewModel.ToggleCollectionWork(collection))throw new InvalidOperationException("Collection fixture membership failed");
                Collections_OnClick(this,new RoutedEventArgs());
            }
            finally{_viewModel.RemoveCollection(collection);}
            Reference_OnClick(this,new RoutedEventArgs());
            string ancient=_viewModel.TextForLanguage("grc");
            var originalMarks=_viewModel.CurrentHighlights.Select(h=>h.Id).ToHashSet(StringComparer.Ordinal);
            if(ancient.Length<8||!_viewModel.AddHighlight("grc",0,8,ancient[..8],"#F7E39C"))
                throw new InvalidOperationException("Synthetic highlight fixture failed");
            try{Highlights_OnClick(this,new RoutedEventArgs());}
            finally
            {
                foreach(var mark in _viewModel.CurrentHighlights.Where(h=>!originalMarks.Contains(h.Id)).ToArray())
                    _viewModel.RemoveHighlight(mark.Id);
            }
            SelectCorpusSearchScope15("δοκιμή",false);
            StartupSettings15_OnClick(this,new RoutedEventArgs());
            var splash=StartupPresentation15.ShowSplash(new StartupPresentation15{Splash=true})
                ??throw new InvalidOperationException("Actual startup splash unavailable");
            try{CaptureWindowVisualEvidence15(splash,folder,"41-startup-splash.png");}
            finally{splash.Close();}
            OpenReleaseUpdates(this,new RoutedEventArgs());
            foreach(string name in new[]{"20-passage-active-sources.png","21-passage-consultation.png","22-named-layouts.png","25-corpus-results.png",
                "26-author-details.png","27-personal-library.png","28-personal-library-compact.png","29-work-details.png","30-paragraph-comparison.png","31-keyboard-help.png","32-a5-preview-cover.png","33-a5-preview-compact.png","34-work-search.png","35-recent-reading.png","36-collections.png","37-glossary.png","38-highlights.png","39-search-scope.png","40-startup-settings.png","41-startup-splash.png","42-preview-updates.png"})
                if(!File.Exists(Path.Combine(folder,name)))throw new InvalidOperationException("Missing specialized dialog: "+name);
        }
        finally
        {
            _specializedEvidenceFolder15=null;
            _viewModel.RemoveNamedLayout15(fixtureName);
        }
    }
}
