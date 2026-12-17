; Inno Setup script for the Library Displayer installer.
; Build with build.ps1, or: iscc /DAppVersion=1.0.0 /DArch=x64 /DSourceExe=..\dist\win-x64\LibraryDisplayer.exe LibraryDisplayer.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef SourceExe
  #define SourceExe "..\dist\win-" + Arch + "\LibraryDisplayer.exe"
#endif

[Setup]
AppId={{B3D6495A-38ED-447C-A03D-522A53F1F891}
AppName=Library Displayer
AppVersion={#AppVersion}
AppVerName=Library Displayer {#AppVersion}
AppPublisher=StudioCrimson
DefaultDirName={autopf}\Library Displayer
DefaultGroupName=Library Displayer
DisableProgramGroupPage=yes
; Installs for the current user without administrator rights. Users can choose all users instead.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
MinVersion=10.0.17763
SetupIconFile=..\Assets\icon.ico
UninstallDisplayIcon={app}\LibraryDisplayer.exe
UninstallDisplayName=Library Displayer
OutputDir=..\dist
OutputBaseFilename=LibraryDisplayer-{#AppVersion}-win-{#Arch}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Assets\Fonts\OFL.txt"; DestDir: "{app}"; DestName: "Barlow-OFL.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Library Displayer"; Filename: "{app}\LibraryDisplayer.exe"
Name: "{autodesktop}\Library Displayer"; Filename: "{app}\LibraryDisplayer.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LibraryDisplayer.exe"; Description: "{cm:LaunchProgram,Library Displayer}"; Flags: nowait postinstall skipifsilent
