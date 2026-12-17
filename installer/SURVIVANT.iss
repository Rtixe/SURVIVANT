#define MyAppName "SURVIVANT"
#define MyAppVersion "2.0.0"
#define MyAppPublisher "Rtixe"
#define MyAppExeName "SURVIVANT.exe"
#define MyUninstallerExeName "SURVIVANT-Supprimer.exe"

[Setup]
AppId={{B2F4D6A8-9C10-4E32-8F54-6A7B8C9D0E11}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\SURVIVANT
DefaultGroupName=SURVIVANT
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=Setup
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
VersionInfoDescription=Installateur et telechargeur SURVIVANT
VersionInfoProductName=SURVIVANT
VersionInfoProductVersion={#MyAppVersion}

[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis :"; Flags: unchecked

[Files]
Source: "..\publish\SURVIVANT.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\\publish-uninstaller\\SURVIVANT-Supprimer.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SURVIVANT"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autoprograms}\\Désinstaller SURVIVANT"; Filename: "{app}\\{#MyUninstallerExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\SURVIVANT"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Installer ou lancer SURVIVANT"; Flags: postinstall shellexec nowait skipifsilent
