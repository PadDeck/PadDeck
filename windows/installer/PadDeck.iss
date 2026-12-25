; Built by CI:  iscc /DArch=x64 /DPadVer=0.1.0 installer\PadDeck.iss
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef PadVer
  #define PadVer "0.0.0"
#endif
[Setup]
AppId={{6E0B2B0C-6B7B-4D7C-9C35-0B1B8B0C7D11}
AppName=PadDeck
AppVersion={#PadVer}
AppPublisher=PadDeck
VersionInfoVersion={#PadVer}
DefaultDirName={localappdata}\Programs\PadDeck
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
OutputBaseFilename=PadDeck-Setup-arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputBaseFilename=PadDeck-Setup
#endif
MinVersion=10.0.19041
OutputDir=..\out
SetupIconFile=..\src\PadDeck\Assets\PadDeck.ico
UninstallDisplayIcon={app}\PadDeck.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Files]
Source: "..\out\{#Arch}\PadDeck.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\PadDeck"; Filename: "{app}\PadDeck.exe"

[Run]
Filename: "{app}\PadDeck.exe"; Description: "{cm:LaunchProgram,PadDeck}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\PadDeck.exe"; Parameters: "--quit"; Flags: runhidden; RunOnceId: "quit"

[UninstallDelete]
Type: files; Name: "{app}\PadDeck-update.exe"
Type: files; Name: "{app}\PadDeck.exe.new"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "PadDeck"; ValueType: none; Flags: uninsdeletevalue

[Code]
procedure Quit();
var Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\PadDeck.exe')) then
  begin
    Exec(ExpandConstant('{app}\PadDeck.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(1500);
  end;
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Quit(); Result := '';
end;
procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then Sleep(1500);
end;
