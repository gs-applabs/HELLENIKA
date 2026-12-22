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
            foreach(string name in new[]{"20-passage-active-sources.png","21-passage-consultation.png","22-named-layouts.png","25-corpus-results.png"})
                if(!File.Exists(Path.Combine(folder,name)))throw new InvalidOperationException("Missing specialized dialog: "+name);
        }
        finally
        {
            _specializedEvidenceFolder15=null;
            _viewModel.RemoveNamedLayout15(fixtureName);
        }
    }
}
