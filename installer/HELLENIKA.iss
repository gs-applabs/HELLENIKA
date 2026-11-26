#ifndef PayloadDir
  #define PayloadDir "..\dist"
#endif
#ifndef OutputFolder
  #define OutputFolder "..\dist"
#endif
#define AppVersion "1.1.0-beta"
#ifdef Fixture
  #define ProductName "HELLENIKA CI FIXTURE - DO NOT DISTRIBUTE"
  #define ProductID "HELLENIKA-CI-TEST"
  #define FileName "HELLENIKA-CI-Setup"
#else
  #define ProductName "HELLENIKA 1.1.0 BETA"
  #define ProductID "HELLENIKA"
  #define FileName "HELLENIKA-1.1.0-BETA-Setup"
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
Name: "greek"; MessagesFile: "compiler:Languages\Greek.isl"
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
Filename: "{app}\HELLENIKA.exe"; Description: "{cm:LaunchProgram,HELLENIKA}"; Flags: nowait postinstall skipifsilent
[Code]
#ifdef ExternalPayload
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Corpus, Manuscript: String;
begin
  Result := '';
  Corpus := ExpandConstant('{src}\Data\hellenika-content.zip');
  Manuscript := ExpandConstant('{src}\Data\Manuscripts-Volume-A.pdf');
  if (not FileExists(Corpus)) or (not FileExists(Manuscript)) then
  begin
    Result := 'Missing offline library files. Extract the complete package.';
    exit;
  end;
  #ifndef Fixture
  if (CompareText(GetSHA256OfFile(Corpus), '478c90a6f13e10b156f32c3c810e0258c6a30d6ecf2b222128b9d3fba8f9961e') <> 0) or
     (CompareText(GetSHA256OfFile(Manuscript), '7b58d559a92e18176a6b9fcebab94d430091ffdaef34c0b9626fda4e69099fd5') <> 0) then
    Result := 'Offline library SHA-256 mismatch. Installation cancelled.';
  #endif
end;
#endif
