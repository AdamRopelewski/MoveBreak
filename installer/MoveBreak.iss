#ifndef AppVersion
  #define AppVersion "0.1.1"
#endif

#define AppName "MoveBreak"
#define AppExeName "MoveBreak.exe"

[Setup]
AppId={{8F7B2E78-DA38-4C89-8F20-56DC9A6A83A1}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=MoveBreak
DefaultDirName={localappdata}\Programs\MoveBreak
DefaultGroupName=MoveBreak
PrivilegesRequired=lowest
OutputDir=..\out\installer
OutputBaseFilename=MoveBreak-Setup-{#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExeName}
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\out\publish\*"; DestDir: "{app}"; Excludes: "Data\exercises.json"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\out\publish\Data\exercises.json"; DestDir: "{app}\Data"; Flags: onlyifdoesntexist

[Icons]
Name: "{group}\MoveBreak"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\MoveBreak"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch MoveBreak"; Flags: nowait postinstall skipifsilent
