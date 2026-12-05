#define RepoRoot SourcePath + "..\"
#ifndef PublishDir
  #define PublishDir RepoRoot + "artifacts\installer-stage\publish"
#endif
#define AppExe PublishDir + "\StarTrailStudio.exe"
#define AppVersion GetStringFileInfo(AppExe, "ProductVersion")
#define AppPublisher GetStringFileInfo(AppExe, "CompanyName")

[Setup]
AppId={{8CBA27D0-5B9A-48E4-AEF3-19B7E1C6A6CB}
AppName=StarTrail Studio
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#GetVersionNumbersString(AppExe)}
DefaultDirName={autopf}\StarTrail Studio
DefaultGroupName=StarTrail Studio
DisableProgramGroupPage=yes
SetupIconFile={#RepoRoot}src\StarTrailStudio.App\Resources\Icons\startrails.ico
UninstallDisplayIcon={app}\StarTrailStudio.exe
OutputDir={#RepoRoot}installer-output
OutputBaseFilename=StarTrailStudio-{#AppVersion}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
LanguageDetectionMethod=uilanguage
ShowLanguageDialog=yes
UsePreviousLanguage=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
PrivilegesRequired=admin
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
english.DesktopIconTask=Create a desktop shortcut
english.ShortcutsGroup=Additional options:
english.RegisterProjects=Register .stproj projects in Open with
english.UserGuide=User guide
english.LaunchApplication=Launch StarTrail Studio
english.OpenUserGuide=Open the user guide
spanish.DesktopIconTask=Crear un acceso directo en el escritorio
spanish.ShortcutsGroup=Opciones adicionales:
spanish.RegisterProjects=Registrar proyectos .stproj en Abrir con
spanish.UserGuide=Guía de usuario
spanish.LaunchApplication=Ejecutar StarTrail Studio
spanish.OpenUserGuide=Abrir la guía de usuario

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIconTask}"; GroupDescription: "{cm:ShortcutsGroup}"; Flags: unchecked
Name: "associateproject"; Description: "{cm:RegisterProjects}"; GroupDescription: "{cm:ShortcutsGroup}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[Icons]
Name: "{group}\StarTrail Studio"; Filename: "{app}\StarTrailStudio.exe"
Name: "{group}\{cm:UserGuide}"; Filename: "{app}\docs\GUIA_USUARIO.es.html"; Languages: spanish
Name: "{group}\{cm:UserGuide}"; Filename: "{app}\docs\USER_GUIDE.en.html"; Languages: english
Name: "{commondesktop}\StarTrail Studio"; Filename: "{app}\StarTrailStudio.exe"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Classes\StarTrailStudio.Project"; ValueType: string; ValueData: "StarTrail Studio Project"; Flags: uninsdeletekey; Tasks: associateproject
Root: HKA; Subkey: "Software\Classes\StarTrailStudio.Project\DefaultIcon"; ValueType: string; ValueData: """{app}\Resources\Icons\startrails-project.ico"",0"; Tasks: associateproject
Root: HKA; Subkey: "Software\Classes\StarTrailStudio.Project\shell\open\command"; ValueType: string; ValueData: """{app}\StarTrailStudio.exe"" ""%1"""; Tasks: associateproject
Root: HKA; Subkey: "Software\Classes\.stproj\OpenWithProgids"; ValueType: string; ValueName: "StarTrailStudio.Project"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: associateproject

[Run]
Filename: "{app}\StarTrailStudio.exe"; Description: "{cm:LaunchApplication}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\docs\GUIA_USUARIO.es.html"; Description: "{cm:OpenUserGuide}"; Flags: shellexec postinstall skipifsilent unchecked; Languages: spanish
Filename: "{app}\docs\USER_GUIDE.en.html"; Description: "{cm:OpenUserGuide}"; Flags: shellexec postinstall skipifsilent unchecked; Languages: english
