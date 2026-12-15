using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Hellenika.Desktop.Wpf;

internal sealed class StartupPresentation15
{
 public bool Splash {get;set;}=true;
 public bool IntroAtStartup {get;set;}
 public string IntroLanguage {get;set;}="greek";
 static string SettingsPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Hellenika-1.5-preview","startup-presentation.json");
 internal static StartupPresentation15 Load()
 {
  try{var f=new FileInfo(SettingsPath);if(!f.Exists||f.Length>16384)return new();return JsonSerializer.Deserialize<StartupPresentation15>(File.ReadAllBytes(f.FullName))??new();}
  catch(Exception){return new();}
 }
 internal void Save()
 {
  string path=SettingsPath;Directory.CreateDirectory(Path.GetDirectoryName(path)!);string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllBytes(tmp,JsonSerializer.SerializeToUtf8Bytes(this));File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static bool IntroAvailable=>false;
 internal static Window? ShowSplash(StartupPresentation15 settings)
 {
  if(!settings.Splash)return null;
  try
  {
   var panel=new StackPanel{Margin=new Thickness(30),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   var icon=new Image{Width=80,Height=80,Margin=new Thickness(0,0,0,14),Source=new BitmapImage(new Uri("pack://application:,,,/Resources/App15-preview.ico"))};panel.Children.Add(icon);
   var ink=Brushes.White;panel.Children.Add(new TextBlock{Text="Ελληνική Γραμματεία",FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=ink,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap});
   panel.Children.Add(new TextBlock{Text="1.5 Preview · GS App Labs",FontSize=13,Foreground=ink,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,8,0,0)});
   panel.Children.Add(new TextBlock{Text="Φόρτωση βιβλιοθήκης…",Foreground=ink,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,18,0,0)});
   var w=new Window{Width=460,Height=280,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowInTaskbar=false,ShowActivated=false,Background=new SolidColorBrush(Color.FromRgb(16,27,48)),Content=panel};
   w.Show();w.Dispatcher.Invoke(()=>{},DispatcherPriority.Render);return w;
  }
  catch(Exception){return null;}
 }
 internal static void ShowSettings(Window owner)
 {
  var settings=Load();var panel=new StackPanel{Margin=new Thickness(18)};
  var splash=new CheckBox{Content="Εμφάνιση splash screen κατά την εκκίνηση",IsChecked=settings.Splash,Margin=new Thickness(0,4,0,12)};
  var intro=new CheckBox{Content="Προβολή εισαγωγικού βίντεο κατά την εκκίνηση",IsChecked=IntroAvailable&&settings.IntroAtStartup,IsEnabled=IntroAvailable,Margin=new Thickness(0,4,0,12)};
  panel.Children.Add(splash);panel.Children.Add(intro);
  panel.Children.Add(new TextBlock{Text=IntroAvailable?"Χρησιμοποιείται το εγκεκριμένο βίντεο της εφαρμογής. Η επιλογή ισχύει στην επόμενη εκκίνηση.":"Δεν υπάρχει εγκεκριμένο βίντεο στον παρόντα κλάδο. Η ρύθμιση παραμένει ανενεργή.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,12)});
  var language=new ComboBox{ItemsSource=new[]{"greek","english"},SelectedItem=settings.IntroLanguage=="english"?"english":"greek",IsEnabled=IntroAvailable,Margin=new Thickness(0,4,0,12)};
  System.Windows.Automation.AutomationProperties.SetName(language,"Γλώσσα χειριστηρίων εισαγωγής");panel.Children.Add(language);
  var actions=new WrapPanel();var save=new Button{Content="Αποθήκευση",IsDefault=true};var cancel=new Button{Content="Ακύρωση",IsCancel=true};actions.Children.Add(save);actions.Children.Add(cancel);panel.Children.Add(actions);
  var dialog=new Window{Owner=owner,Title="Ρυθμίσεις εισαγωγής και εκκίνησης",Width=520,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};
  
  save.Click+=(_,_)=>{try{settings.Splash=splash.IsChecked==true;settings.IntroAtStartup=IntroAvailable&&intro.IsChecked==true;settings.IntroLanguage=language.SelectedItem as string??"greek";settings.Save();dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,"Αποτυχία αποθήκευσης: "+ex.Message);}};
  dialog.ShowDialog();
 }
}
