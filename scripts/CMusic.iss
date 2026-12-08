; CMusic Windows installer.
; Compiled by package-CMusic-windows.ps1 with AppVersion, SourceDir and OutputDir defines.

#ifndef AppVersion
#define AppVersion "0.0.1"
#endif
#ifndef SourceDir
#define SourceDir "..\artifacts\publish\win-x64\CMusic"
#endif
#ifndef OutputDir
#define OutputDir "..\artifacts\release"
#endif

[Setup]
AppId={{D8C4C4F0-7B4D-4A74-A67C-2B4B1D7B9A31}
AppName=CMusic
AppVersion={#AppVersion}
AppPublisher=dotnet9
AppSupportURL=https://github.com/dotnet9/CMusic
DefaultDirName={localappdata}\Programs\CMusic
DefaultGroupName=CMusic
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename=CMusic-v{#AppVersion}-win-x64-setup
SetupIconFile=..\brand\cmusic\logo.ico
UninstallDisplayIcon={app}\CMusic.exe
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
DisableWelcomePage=yes
DisableReadyPage=yes
CloseApplications=yes
RestartApplications=yes
CloseApplicationsFilter=CMusic.exe

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\CMusic"; Filename: "{app}\CMusic.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\CMusic.exe"; WorkingDir: "{app}"; Description: "Launch CMusic"; Flags: postinstall nowait skipifsilent
