; Your Focus Windows installer (Inno Setup 6)
; Compile on the build PC: "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" installer\YourFocus.iss

#define MyAppName "Your Focus"
#define MyAppExe "YourFocus"
#define MyAppVersion "1.0"
#define MyAppPublisher "Tom Rehaag"

[Setup]
AppId={{8F4E2B71-6C3A-4E9D-9B15-FOKUSZEIT001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppExe}
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExe}.exe
OutputDir=C:\Users\mato\fkz_out
OutputBaseFilename={#MyAppExe}_Setup_{#MyAppVersion}
SetupIconFile=C:\Users\mato\FokusZeit-Win\Assets\app.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequiredOverridesAllowed=dialog
DisableProgramGroupPage=yes
ShowLanguageDialog=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional tasks:"

[Files]
Source: "C:\Users\mato\fkz_pub\{#MyAppExe}.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}.exe"
Name: "{autoprograms}\{#MyAppName} uninstall"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExe}.exe"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "%APPDATA%\{#MyAppExe}"
