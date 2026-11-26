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
#ifdef ExternalPayload
Source: "{src}\HELLENIKA.exe"; DestDir: "{app}"; Flags: external ignoreversion
#else
Source: "{#PayloadDir}\HELLENIKA.exe"; DestDir: "{app}"; Flags: ignoreversion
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
  Payload, HashPath, Expected: String;
  Raw: AnsiString;
  Code: Integer;
begin
  Result := '';
  Payload := ExpandConstant('{src}\HELLENIKA.exe');
  HashPath := ExpandConstant('{src}\HELLENIKA.exe.sha256');
  if (not FileExists(Payload)) or (not LoadStringFromFile(HashPath, Raw)) then
  begin
    Result := 'Missing HELLENIKA.exe or its SHA-256 file. Extract the complete package.';
    exit;
  end;
  Expected := Trim(String(Raw));
  if (Length(Expected) <> 64) or (CompareText(GetSHA256OfFile(Payload), Expected) <> 0) then
  begin
    Result := 'Payload SHA-256 mismatch.';
    exit;
  end;
  #ifdef Fixture
  if not Exec(Payload, '--verify-overlay', ExpandConstant('{src}'), SW_HIDE, ewWaitUntilTerminated, Code) then
  #else
  if not Exec(Payload, '--verify-production', ExpandConstant('{src}'), SW_HIDE, ewWaitUntilTerminated, Code) then
  #endif
  begin
    Result := 'Cannot start payload verification.';
    exit;
  end;
  if Code <> 0 then Result := 'The application library failed verification. Installation cancelled.';
end;
#endif
