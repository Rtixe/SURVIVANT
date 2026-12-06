#define MyAppName "SURVIVANT"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "Rtixe"
#define MyAppExeName "SURVIVANT.exe"

[Setup]
AppId={{B2F4D6A8-9C10-4E32-8F54-6A7B8C9D0E11}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={userprofile}\Downloads
DefaultGroupName=SURVIVANT
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=setup_survivantv1
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=lowest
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

[Files]
Source: "..\publish\SURVIVANT.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SURVIVANT"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\SURVIVANT"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Lancer SURVIVANT"; Flags: postinstall nowait skipifsilent
