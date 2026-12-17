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
 public bool IntroAtStartup {get;set;}
 public string IntroLanguage {get;set;}="greek";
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
   settings.IntroLanguage=settings.IntroLanguage=="english"?"english":"greek";
   // Preserve the saved opt-in if the original asset is temporarily unavailable.
   return settings;
  }
  catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){return new();}
 }
 internal void Save()
 {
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
   w=new Window{Width=460,Height=280,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowInTaskbar=false,ShowActivated=false,Background=SystemParameters.HighContrast?SystemColors.WindowBrush:new SolidColorBrush(Color.FromRgb(16,27,48)),Content=panel};
   System.Windows.Automation.AutomationProperties.SetName(w,"HELLENIKA · Φόρτωση βιβλιοθήκης");
   w.Show();w.Dispatcher.Invoke(()=>{},DispatcherPriority.Render);return w;
  }
  catch(Exception){try{w?.Close();}catch(InvalidOperationException){}return null;}
 }
 internal static void ShowSettings(Window owner)
 {
  var settings=Load();bool introAvailable=IntroAvailable;var panel=new StackPanel{Margin=new Thickness(18)};
  var splash=new CheckBox{Content="Εμφάνιση splash screen κατά την εκκίνηση",IsChecked=settings.Splash,Margin=new Thickness(0,4,0,12)};
  var intro=new CheckBox{Content="Προβολή εισαγωγικού βίντεο κατά την εκκίνηση",IsChecked=settings.IntroAtStartup,IsEnabled=introAvailable,Margin=new Thickness(0,4,0,12)};
  panel.Children.Add(splash);panel.Children.Add(intro);
  panel.Children.Add(new TextBlock{Text=introAvailable?"Χρησιμοποιείται το εγκεκριμένο τοπικό βίντεο της εφαρμογής. Η αυτόματη αναπαραγωγή σέβεται τη μειωμένη κίνηση και την υψηλή αντίθεση.":"Δεν υπάρχει εγκεκριμένο βίντεο στον παρόντα κλάδο. Η ρύθμιση παραμένει ανενεργή.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,12)});
  var language=new ComboBox{ItemsSource=new[]{"greek","english"},SelectedItem=settings.IntroLanguage=="english"?"english":"greek",IsEnabled=introAvailable,Margin=new Thickness(0,4,0,12)};
  System.Windows.Automation.AutomationProperties.SetName(language,"Γλώσσα χειριστηρίων εισαγωγής");panel.Children.Add(language);
  var actions=new WrapPanel();var save=new Button{Content="Αποθήκευση",IsDefault=true};var cancel=new Button{Content="Ακύρωση",IsCancel=true};actions.Children.Add(save);actions.Children.Add(cancel);panel.Children.Add(actions);
  var dialog=new Window{Owner=owner,Title="Ρυθμίσεις εισαγωγής και εκκίνησης",Width=520,MinWidth=360,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};
  dialog.SetResourceReference(Window.BackgroundProperty,"ShellBrush");
  dialog.SetResourceReference(Window.ForegroundProperty,"ForegroundBrush");
  dialog.SourceInitialized+=(_,_)=>ThemeManager.ApplyTitleBar(dialog);
  
  var replay=new Button{Content="Προβολή τώρα",IsEnabled=introAvailable};actions.Children.Add(replay);
  replay.Click+=(_,_)=>{try{ApprovedIntro15.Play(language.SelectedItem as string??"greek",dialog);}catch(Exception ex){MessageBox.Show(dialog,"Η εισαγωγή δεν είναι διαθέσιμη: "+ex.Message);}};
  save.Click+=(_,_)=>{try{settings.Splash=splash.IsChecked==true;if(introAvailable){settings.IntroAtStartup=intro.IsChecked==true;settings.IntroLanguage=language.SelectedItem as string??"greek";}settings.Save();dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,"Αποτυχία αποθήκευσης: "+ex.Message);}};
  dialog.ShowDialog();
 }
}
