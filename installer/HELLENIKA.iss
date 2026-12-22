#ifndef PayloadDir
  #define PayloadDir "..\dist"
#endif
#ifndef OutputFolder
  #define OutputFolder "..\dist"
#endif
#define AppVersion "1.5.0-beta"
#ifdef Fixture
  #define ProductName "HELLENIKA CI FIXTURE - DO NOT DISTRIBUTE"
  #define ProductID "HELLENIKA-CI-TEST"
  #define FileName "HELLENIKA-CI-Setup"
#else
  #define ProductName "HELLENIKA 1.5.0 BETA"
  #define ProductID "HELLENIKA"
  #define FileName "HELLENIKA-1.5.0-BETA-Setup"
#endif
[Setup]
AppId={#ProductID}
AppName={#ProductName}
AppVersion={#AppVersion}
AppPublisher=GS App Labs
AppPublisherURL=https://github.com/gs-applabs/HELLENIKA
DefaultDirName={localappdata}\Programs\{#ProductID}
DefaultGroupName={#ProductID}
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputFolder}
OutputBaseFilename={#FileName}
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\HELLENIKA.exe
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\Hellenika.Desktop.Wpf\Resources\Hellenika.ico
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "greek"; MessagesFile: "languages\Greek.isl"
[CustomMessages]
english.RepairTitle=Repair HELLENIKA installation
greek.RepairTitle=Επιδιόρθωση εγκατάστασης HELLENIKA
english.RepairDetails=Restore the installed reader and offline library without resetting personal settings or reading history.
greek.RepairDetails=Επαναφορά της εγκατεστημένης εφαρμογής και βιβλιοθήκης χωρίς επαναφορά προσωπικών ρυθμίσεων ή ιστορικού ανάγνωσης.
english.RepairUnavailable=Repair requires the matching installed version, product and location.
greek.RepairUnavailable=Απαιτείται ίδια εγκατεστημένη έκδοση, προϊόν και διαδρομή.
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifdef ExternalPayload
Source: "{src}\Data\hellenika-content.zip"; DestDir: "{app}\Data"; Flags: external ignoreversion
Source: "{src}\Data\Manuscripts-Volume-A.pdf"; DestDir: "{app}\Data"; Flags: external ignoreversion
#endif
[Icons]
Name: "{autoprograms}\{#ProductID}"; Filename: "{app}\HELLENIKA.exe"
Name: "{autodesktop}\{#ProductID}"; Filename: "{app}\HELLENIKA.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\HELLENIKA.exe"; Description: "{cm:LaunchProgram,HELLENIKA}"; Flags: nowait postinstall skipifsilent; Check: IsNormalInstall
[Code]
const
  RepairKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#ProductID}_is1';
var
  RepairMode: Boolean;
  RepairDir: String;

function ReadRepairTarget(var Dir: String): Boolean;
var
  Version: String;
begin
  Dir := '';
  Result := RegQueryStringValue(HKCU, RepairKey, 'DisplayVersion', Version) and
    (Version = '{#AppVersion}') and
    RegQueryStringValue(HKCU, RepairKey, 'InstallLocation', Dir) and (Dir <> '');
  if Result then Dir := RemoveBackslashUnlessRoot(Dir);
end;

function IsNormalInstall: Boolean;
begin
  Result := not RepairMode;
end;

function InitializeSetup: Boolean;
var
  I: Integer;
  ExplicitRepair: Boolean;
begin
  ExplicitRepair := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/REPAIR') = 0 then ExplicitRepair := True;
  RepairMode := ReadRepairTarget(RepairDir);
  Result := not ExplicitRepair or RepairMode;
  if not Result then
  begin
    Log('Repair refused: matching installed product and version required.');
    SuppressibleMsgBox(CustomMessage('RepairUnavailable'), mbError, MB_OK, IDOK);
  end;
end;

procedure InitializeWizard();
begin
  if RepairMode then
  begin
    WizardForm.Caption := CustomMessage('RepairTitle');
    WizardForm.WelcomeLabel1.Caption := CustomMessage('RepairTitle');
    WizardForm.WelcomeLabel2.Caption := CustomMessage('RepairDetails');
    WizardForm.DirEdit.Text := RepairDir;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := RepairMode and ((PageID = wpSelectDir) or (PageID = wpSelectTasks));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  CurrentDir: String;
  #ifdef ExternalPayload
  Corpus, Manuscript: String;
  #endif
begin
  Result := '';
  if RepairMode then
  begin
    if not ReadRepairTarget(CurrentDir) then Result := CustomMessage('RepairUnavailable')
    else if (CompareText(CurrentDir, RepairDir) <> 0) or
      (CompareText(RemoveBackslashUnlessRoot(WizardDirValue), RepairDir) <> 0) then
      Result := CustomMessage('RepairUnavailable');
    if Result <> '' then Exit;
  end;
  #ifdef ExternalPayload
  Corpus := ExpandConstant('{src}\Data\hellenika-content.zip');
  Manuscript := ExpandConstant('{src}\Data\Manuscripts-Volume-A.pdf');
  if (not FileExists(Corpus)) or (not FileExists(Manuscript)) then
  begin
    Result := 'Missing offline library files. Extract the complete package.';
    exit;
  end;
  #ifndef Fixture
  if (CompareText(GetSHA256OfFile(Corpus), '77bb94491158e777335f15506014ffcd6674123799310ecfac900d76bb676716') <> 0) or
     (CompareText(GetSHA256OfFile(Manuscript), '7b58d559a92e18176a6b9fcebab94d430091ffdaef34c0b9626fda4e69099fd5') <> 0) then
    Result := 'Offline library SHA-256 mismatch. Installation cancelled.';
  #endif
  #endif
end;
