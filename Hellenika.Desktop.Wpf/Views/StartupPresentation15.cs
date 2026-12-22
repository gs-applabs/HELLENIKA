using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hellenika.Desktop.Wpf.Services;
namespace Hellenika.Desktop.Wpf;

internal sealed class StartupPresentation15
{
 public bool Splash {get;set;}=true;
 // Legacy bool stays readable and writable so existing 1.5 preview preferences migrate.
 public bool IntroAtStartup {get;set;}
 public string? IntroMode {get;set;}
 public bool IntroCompleted {get;set;}
 public double IntroVolume {get;set;}=0.65;
 public bool IntroMuted {get;set;}
 public string IntroLanguage {get;set;}="greek";
 internal string EffectiveMode=>IntroMode switch
 {
  "never"=>"never","once"=>"once","always"=>"always",
  null=>IntroAtStartup?"always":"never",
  _=>"never"
 };
 internal bool ShouldPlayAtStartup=>EffectiveMode=="always"||(EffectiveMode=="once"&&!IntroCompleted);
 internal void Normalize()
 {
  IntroMode=EffectiveMode;
  IntroAtStartup=IntroMode!="never";
  IntroVolume=double.IsFinite(IntroVolume)?Math.Clamp(IntroVolume,0,1):0.65;
  IntroLanguage=IntroLanguage=="english"?"english":"greek";
 }
 internal void SetMode(string mode)
 {
  if(mode!="never"&&mode!="once"&&mode!="always")throw new ArgumentOutOfRangeException(nameof(mode));
  if(EffectiveMode!=mode&&mode=="once")IntroCompleted=false;
  IntroMode=mode;IntroAtStartup=mode!="never";
 }
 internal void RecordCompletedPlayback(bool completed)
 {
  if(completed&&EffectiveMode=="once")IntroCompleted=true;
 }
 static string SettingsPath=>ProfilePaths.IsTest
  ?Path.Combine(ProfilePaths.Root,"startup-presentation.json")
  :Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Hellenika-1.5-preview","startup-presentation.json");
 internal static StartupPresentation15 Load()
 {
  try
  {
   using var input=new FileStream(SettingsPath,FileMode.Open,FileAccess.Read,FileShare.Read);
   if(input.Length>16384)return new();
   var bytes=new byte[(int)input.Length];input.ReadExactly(bytes);
   if(input.ReadByte()!=-1)return new();
   var settings=JsonSerializer.Deserialize<StartupPresentation15>(bytes)??new();
   settings.Normalize();
   // Preserve the saved opt-in if the original asset is temporarily unavailable.
   return settings;
  }
  catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){return new();}
 }
 internal void Save()
 {
  Normalize();
  string path=SettingsPath;Directory.CreateDirectory(Path.GetDirectoryName(path)!);string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try
  {
   using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
   {JsonSerializer.Serialize(output,this);output.Flush(true);}
   File.Move(tmp,path,true);
  }
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static bool IntroAvailable=>ApprovedIntro15.Available;
 internal static Window? ShowSplash(StartupPresentation15 settings)
 {
  if(!settings.Splash)return null;
  Window? w=null;
  try
  {
   var panel=new StackPanel{Margin=new Thickness(30),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   var icon=new Image{Width=80,Height=80,Margin=new Thickness(0,0,0,14),Source=new BitmapImage(new Uri("pack://application:,,,/Resources/App15-preview.ico"))};panel.Children.Add(icon);
   var ink=SystemParameters.HighContrast?SystemColors.WindowTextBrush:Brushes.White;panel.Children.Add(new TextBlock{Text="Ελληνική Γραμματεία",FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=ink,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap});
   panel.Children.Add(new TextBlock{Text="1.5 Preview · GS App Labs",FontSize=13,Foreground=ink,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,8,0,0)});
   panel.Children.Add(new TextBlock{Text="Φόρτωση βιβλιοθήκης…",Foreground=ink,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,18,0,0)});
   var shell=new Grid();shell.Children.Add(panel);
   w=new Window{Width=460,Height=280,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowInTaskbar=false,ShowActivated=false,Background=SystemParameters.HighContrast?SystemColors.WindowBrush:new SolidColorBrush(Color.FromRgb(16,27,48)),Content=shell};
   System.Windows.Automation.AutomationProperties.SetName(w,"HELLENIKA · Φόρτωση βιβλιοθήκης");
   w.Show();w.Dispatcher.Invoke(()=>{},DispatcherPriority.Render);return w;
  }
  catch(Exception){try{w?.Close();}catch(InvalidOperationException){}return null;}
 }
 internal static void ShowSettings(Window owner)=>CreateSettingsWindow(owner).ShowDialog();
 internal static Window CreateSettingsWindow(Window owner)
 {
  var settings=Load();bool introAvailable=IntroAvailable;var panel=new StackPanel{Margin=new Thickness(18)};
  var splash=new CheckBox{Content="Εμφάνιση splash screen κατά την εκκίνηση",IsChecked=settings.Splash,Margin=new Thickness(0,4,0,12)};
  var intro=new ComboBox{IsEnabled=introAvailable,Margin=new Thickness(0,4,0,12)};
  intro.Items.Add(new ComboBoxItem{Content="Ποτέ",Tag="never"});
  intro.Items.Add(new ComboBoxItem{Content="Μία φορά (μέχρι πλήρη προβολή)",Tag="once"});
  intro.Items.Add(new ComboBoxItem{Content="Σε κάθε εκκίνηση",Tag="always"});
  intro.SelectedIndex=settings.EffectiveMode=="once"?1:settings.EffectiveMode=="always"?2:0;
  System.Windows.Automation.AutomationProperties.SetName(intro,"Συχνότητα προβολής εισαγωγής");
  panel.Children.Add(new TextBlock{Text="Εμφάνιση κατά την εκκίνηση",FontSize=19,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
  panel.Children.Add(splash);
  panel.Children.Add(new TextBlock{Text="Εισαγωγικό βίντεο",FontWeight=FontWeights.SemiBold});
  panel.Children.Add(intro);
  panel.Children.Add(new TextBlock{Text=introAvailable?"Χρησιμοποιείται το εγκεκριμένο τοπικό βίντεο της εφαρμογής. Η αυτόματη αναπαραγωγή σέβεται τη μειωμένη κίνηση και την υψηλή αντίθεση.":"Δεν υπάρχει εγκεκριμένο βίντεο στον παρόντα κλάδο. Η ρύθμιση παραμένει ανενεργή.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,12)});
  var language=new ComboBox{IsEnabled=introAvailable,Margin=new Thickness(0,4,0,12)};
  language.Items.Add(new ComboBoxItem{Content="Ελληνικά",Tag="greek"});
  language.Items.Add(new ComboBoxItem{Content="English",Tag="english"});
  language.SelectedIndex=settings.IntroLanguage=="english"?1:0;
  string SelectedLanguage()=>(language.SelectedItem as ComboBoxItem)?.Tag as string??"greek";
  panel.Children.Add(new TextBlock{Text="Γλώσσα χειριστηρίων εισαγωγής",TextWrapping=TextWrapping.Wrap});
  System.Windows.Automation.AutomationProperties.SetName(language,"Γλώσσα χειριστηρίων εισαγωγής");panel.Children.Add(language);
  var mute=new CheckBox{Content="Σίγαση εισαγωγής",IsChecked=settings.IntroMuted,IsEnabled=introAvailable,Margin=new Thickness(0,4,0,4)};
  var volume=new Slider{Minimum=0,Maximum=100,Value=settings.IntroVolume*100,TickFrequency=5,SmallChange=5,LargeChange=10,IsEnabled=introAvailable&&!settings.IntroMuted,Margin=new Thickness(0,4,0,8)};
  System.Windows.Automation.AutomationProperties.SetName(volume,"Ένταση εισαγωγικού βίντεο");
  var volumeLabel=new TextBlock{Text=$"Ένταση: {volume.Value:0}%"};
  volume.ValueChanged+=(_,_)=>volumeLabel.Text=$"Ένταση: {volume.Value:0}%";
  mute.Checked+=(_,_)=>volume.IsEnabled=false;
  mute.Unchecked+=(_,_)=>volume.IsEnabled=introAvailable;
  panel.Children.Add(mute);panel.Children.Add(volumeLabel);panel.Children.Add(volume);
  var actions=new WrapPanel();var save=new Button{Content="Αποθήκευση",IsDefault=true};var cancel=new Button{Content="Ακύρωση",IsCancel=true};actions.Children.Add(save);actions.Children.Add(cancel);
  actions.Margin=new Thickness(12);actions.HorizontalAlignment=HorizontalAlignment.Right;
  var shell=new DockPanel();DockPanel.SetDock(actions,Dock.Bottom);shell.Children.Add(actions);
  var scroll=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  shell.Children.Add(scroll);
  var dialog=new Window{Owner=owner,Title="Ρυθμίσεις εισαγωγής και εκκίνησης",Width=560,MinWidth=360,MaxHeight=Math.Max(240,SystemParameters.WorkArea.Height-40),SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=shell};
  dialog.SetResourceReference(Window.BackgroundProperty,"ShellBrush");
  dialog.SetResourceReference(Window.ForegroundProperty,"ForegroundBrush");
  dialog.SourceInitialized+=(_,_)=>ThemeManager.ApplyTitleBar(dialog);
  
  var replay=new Button{Content="Προβολή τώρα",IsEnabled=introAvailable};actions.Children.Add(replay);
  replay.Click+=(_,_)=>{try{ApprovedIntro15.Play(SelectedLanguage(),dialog,volume:volume.Value/100,muted:mute.IsChecked==true);}catch(Exception ex){MessageBox.Show(dialog,"Η εισαγωγή δεν είναι διαθέσιμη: "+ex.Message);}};
  save.Click+=(_,_)=>{try{
   settings.Splash=splash.IsChecked==true;
   if(introAvailable)
   {
    settings.SetMode((intro.SelectedItem as ComboBoxItem)?.Tag as string??"never");
    settings.IntroLanguage=SelectedLanguage();
    settings.IntroVolume=volume.Value/100;settings.IntroMuted=mute.IsChecked==true;
   }
   settings.Save();dialog.DialogResult=true;
  }catch(Exception ex){MessageBox.Show(dialog,"Αποτυχία αποθήκευσης: "+ex.Message);}};
  return dialog;
 }
}
