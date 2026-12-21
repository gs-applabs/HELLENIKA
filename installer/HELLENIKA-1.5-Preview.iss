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
#if GetVersionNumbersString(PayloadDir + "\Hellenika.Desktop.Wpf.dll") != "1.5.0.0"
  #error Wrong application file version; preview 1.5 required
#endif
; PayloadDir is an absolute publish directory supplied by the build caller.
#define WpfPinFile (PayloadDir + "\opsis-wpf-pin.ini")
#if !FileExists(WpfPinFile)
  #error Missing canonical WPF publish pin
#endif
#define WpfPinnedVersion ReadIni(WpfPinFile, "Wpf", "FileVersion", "")
#define WpfPinnedHash ReadIni(WpfPinFile, "Wpf", "Sha256", "")
#if WpfPinnedVersion == "" || Len(WpfPinnedHash) != 64
  #error Incomplete WPF publish pin
#endif
#if GetVersionNumbersString(PayloadDir + "\Opsis.UI.Wpf.dll") != WpfPinnedVersion
  #error Wrong shared WPF library product version
#endif
#if LowerCase(GetSHA256OfFile(PayloadDir + "\Opsis.UI.Wpf.dll")) != LowerCase(WpfPinnedHash)
  #error Shared WPF library does not match the publish pin
#endif
#ifdef PreviewFixture
  #define ProductID "GSAppLabs.HELLENIKA.Preview15.CIFixture"
  #define ProductName "HELLENIKA 1.5 CI FIXTURE - NOT PRODUCTION"
  #define SetupName "HELLENIKA-1.5-CI-FIXTURE-Setup-x64"
  #if !FileExists(PayloadDir + "\ci-fixture-only.txt")
    #error Explicit CI fixture marker missing
  #endif
#else
  #define ProductID "GSAppLabs.HELLENIKA.Preview15"
  #define ProductName "HELLENIKA 1.5 Preview"
  #define SetupName "HELLENIKA-1.5-Preview-Setup-x64"
  #if FileExists(PayloadDir + "\ci-fixture-only.txt")
    #error CI fixture cannot enter the normal preview installer
  #endif
#endif
#define PreviewVersion "1.5.0-alpha.15"
[Setup]
AppId={#ProductID}
AppName={#ProductName}
AppVersion={#PreviewVersion}
AppPublisher=GS App Labs
DefaultDirName={localappdata}\Programs\{#ProductID}
DisableDirPage=yes
DisableWelcomePage=no
UsePreviousAppDir=no
DefaultGroupName={#ProductID}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputFolder}
OutputBaseFilename={#SetupName}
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
[CustomMessages]
english.RepairWelcome=The same preview version is installed. Setup will reinstall the preview program files. Your personal library profile is retained.
greek.RepairWelcome=Η ίδια έκδοση Preview είναι εγκατεστημένη. Το Setup θα επανεγκαταστήσει τα αρχεία της εφαρμογής. Το προσωπικό προφίλ βιβλιοθήκης διατηρείται.
english.RepairVersionRequired=Repair requires the same installed preview version and its isolated installation directory.
greek.RepairVersionRequired=Η επιδιόρθωση απαιτεί την ίδια εγκατεστημένη έκδοση Preview και τον απομονωμένο φάκελό της.
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifndef PreviewFixture
[Icons]
Name: "{autoprograms}\HELLENIKA 1.5 Preview"; Filename: "{app}\{#PreviewExe}"
Name: "{autodesktop}\HELLENIKA 1.5 Preview"; Filename: "{app}\{#PreviewExe}"; Tasks: desktopicon
#if FileExists(PayloadDir + "\assets\intro\hellenika-intro.mp4")
[Run]
Filename: "{app}\{#PreviewExe}"; Parameters: "--play-preview-intro"; Description: "Play the approved HELLENIKA introduction"; Flags: postinstall skipifsilent unchecked nowait runasoriginaluser
#endif
#endif
[Code]
// Explicit /REPAIR=1 never silently becomes a fresh install or downgrade.
// Same-version normal setup also presents the existing reinstall path.
function PreviewRepairRequested: Boolean;
begin
  Result := ExpandConstant('{param:REPAIR|0}') = '1';
end;

function ExactPreviewInstalled: Boolean;
var
  Version, Location, Key: String;
begin
  Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#ProductID}_is1';
  Result := False;
  if not RegQueryStringValue(HKCU, Key, 'DisplayVersion', Version) then Exit;
  if Version <> '{#PreviewVersion}' then Exit;
  if not RegQueryStringValue(HKCU, Key, 'InstallLocation', Location) then Exit;
  Result := CompareText(RemoveBackslashUnlessRoot(Location),
    RemoveBackslashUnlessRoot(ExpandConstant('{localappdata}\Programs\{#ProductID}'))) = 0;
end;

procedure InitializeWizard;
begin
  if ExactPreviewInstalled then
    WizardForm.WelcomeLabel2.Caption := CustomMessage('RepairWelcome');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if PreviewRepairRequested and not ExactPreviewInstalled then
  begin
    Result := CustomMessage('RepairVersionRequired');
    Exit;
  end;
  if CompareText(ExpandConstant('{app}'), ExpandConstant('{localappdata}\Programs\{#ProductID}')) <> 0 then
    Result := 'Preview must use its isolated installation directory.';
end;
