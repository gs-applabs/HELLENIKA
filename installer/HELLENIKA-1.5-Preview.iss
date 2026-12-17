; Preview only; stable installer remains unchanged.
#ifndef PayloadDir
  #error Supply /DPayloadDir with isolated preview publish directory
#endif
#ifndef OutputFolder
  #define OutputFolder "..\dist\preview15"
#endif
#define PreviewExe "HELLENIKA.exe"
#if !FileExists(PayloadDir + "\" + PreviewExe)
  #error Preview executable missing
#endif
; Explicitly require a clean, self-contained, non-single-file .NET 11 publish.
#if !FileExists(PayloadDir + "\Hellenika.Desktop.Wpf.dll") || !FileExists(PayloadDir + "\Hellenika.Desktop.Wpf.deps.json") || !FileExists(PayloadDir + "\Hellenika.Desktop.Wpf.runtimeconfig.json") || !FileExists(PayloadDir + "\coreclr.dll") || !FileExists(PayloadDir + "\Opsis.UI.Wpf.dll")
  #error Preview payload must be a self-contained non-single-file publish with the shared WPF DLL
#endif
#if GetFileVersion(PayloadDir + "\Hellenika.Desktop.Wpf.dll") != "1.5.0.0"
  #error Wrong application file version; preview 1.5 required
#endif
#define WpfPinFile ExpandFileName(PayloadDir + "\opsis-wpf-pin.ini")
#if !FileExists(WpfPinFile)
  #error Missing canonical WPF publish pin
#endif
#define WpfPinnedVersion ReadIni(WpfPinFile, "Wpf", "FileVersion", "")
#define WpfPinnedHash ReadIni(WpfPinFile, "Wpf", "Sha256", "")
#if WpfPinnedVersion == "" || Len(WpfPinnedHash) != 64
  #error Incomplete WPF publish pin
#endif
#if GetFileVersion(PayloadDir + "\Opsis.UI.Wpf.dll") != WpfPinnedVersion
  #error Wrong shared WPF library product version
#endif
#if LowerCase(GetSHA256OfFile(PayloadDir + "\Opsis.UI.Wpf.dll")) != LowerCase(WpfPinnedHash)
  #error Shared WPF library does not match the publish pin
#endif
#define ProductID "GSAppLabs.HELLENIKA.Preview15"
[Setup]
AppId={#ProductID}
AppName=HELLENIKA 1.5 Preview
AppVersion=1.5.0-alpha.15
AppPublisher=GS App Labs
DefaultDirName={localappdata}\Programs\{#ProductID}
DisableDirPage=yes
UsePreviousAppDir=no
DefaultGroupName={#ProductID}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputFolder}
OutputBaseFilename=HELLENIKA-1.5-Preview-Setup-x64
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\{#PreviewExe}
; Do not force-close the reader or replace files while its preview session is open.
AppMutex=Local\GSAppLabs.HELLENIKA.Reader.Preview15
CloseApplications=no
RestartApplications=no
SetupIconFile=..\Hellenika.Desktop.Wpf\Resources\App15-preview.ico
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "greek"; MessagesFile: "languages\Greek.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\HELLENIKA 1.5 Preview"; Filename: "{app}\{#PreviewExe}"
Name: "{autodesktop}\HELLENIKA 1.5 Preview"; Filename: "{app}\{#PreviewExe}"; Tasks: desktopicon
#if FileExists(PayloadDir + "\assets\intro\hellenika-intro.mp4")
[Run]
Filename: "{app}\{#PreviewExe}"; Parameters: "--play-preview-intro"; Description: "Play the approved HELLENIKA introduction"; Flags: postinstall skipifsilent unchecked nowait runasoriginaluser
#endif
[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if CompareText(ExpandConstant('{app}'), ExpandConstant('{localappdata}\Programs\{#ProductID}')) <> 0 then
    Result := 'Preview must use its isolated installation directory.';
end;
