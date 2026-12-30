#define AppVersion "1.0.10"
#define Payload "..\build\publish-1.0.10"

[Setup]
AppId={{0047ED29-E5C6-44C7-B2FF-1803D7E39334}
AppName=DNO.FPS
AppVersion={#AppVersion}
AppPublisher=DNO-iT
DefaultDirName={autopf}\DNO.FPS
DefaultGroupName=DNO.FPS
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
AppMutex=DNO.FPS.Main
SetupIconFile=..\assets\DNO.FPS.ico
UninstallDisplayIcon={app}\DNO.FPS.exe
OutputDir=..\releases\1.0.10\windows
OutputBaseFilename=DNO.FPS-Setup-{#AppVersion}-x64
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\DNO.FPS"; Filename: "{app}\DNO.FPS.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\DNO.FPS.exe"; Description: "Запустить DNO.FPS"; Flags: nowait postinstall skipifsilent runascurrentuser
Filename: "https://pawnio.eu/"; Description: "Открыть официальный сайт PawnIO (для аппаратных датчиков CPU)"; Flags: shellexec postinstall skipifsilent unchecked
