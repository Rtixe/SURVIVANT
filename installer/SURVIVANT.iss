#define MyAppName "SURVIVANT"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "Rtixe"
#define MyAppExeName "SURVIVANT.exe"

[Setup]
AppId={{A4D0A0E9-DA5D-4D4C-8E0C-2F6A1D4B8F31}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\SURVIVANT
DefaultGroupName=SURVIVANT
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=setup_survivantv1
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=admin
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
Uninstallable=yes
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Installateur de SURVIVANT
VersionInfoProductName=SURVIVANT
VersionInfoProductVersion={#MyAppVersion}

[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis :"; Flags: unchecked

[Dirs]
Name: "{app}\Launcher"
Name: "{app}\Versions"
Name: "{app}\Assets"
Name: "{app}\Assets\Arcanum"
Name: "{app}\Runtime"
Name: "{app}\Manifests"

[Files]
Source: "..\publish\SURVIVANT.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SURVIVANT"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\SURVIVANT"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Lancer SURVIVANT"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\Launcher"
Type: filesandordirs; Name: "{app}\Versions"
Type: filesandordirs; Name: "{app}\Assets"
Type: filesandordirs; Name: "{app}\Runtime"
Type: filesandordirs; Name: "{app}\Manifests"
