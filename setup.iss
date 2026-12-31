[Setup]
AppName=SalaStream
AppVersion=0.2.0-alpha
AppPublisher=Jay Amiel Ajoc
DefaultDirName={localappdata}\Programs\SalaStream
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
OutputBaseFilename=SalaStream-Setup
OutputDir=dist
Compression=lzma2
SolidCompression=yes
DisableProgramGroupPage=yes
WizardStyle=modern
UninstallDisplayIcon={app}\SalaStream.exe
[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
[Icons]
Name: "{userprograms}\SalaStream"; Filename: "{app}\SalaStream.exe"
Name: "{userdesktop}\SalaStream"; Filename: "{app}\SalaStream.exe"
[Run]
Filename: "{app}\SalaStream.exe"; Description: "Set up my TV"; Flags: postinstall nowait skipifsilent
