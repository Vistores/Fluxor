#define AppName "Fluxor"
#define Version GetFileVersion("..\artifacts\Studio\Fluxor.App.exe")
#define ShortVersion Copy(Version, 1, RPos(".", Version) - 1)

[Setup]
AppId={{E4762A39-4D34-4DC1-9729-3BE0F3B4A1B4}
AppName={#AppName}
AppVersion={#ShortVersion}
AppPublisher=Dokzya_dev
AppPublisherURL=https://dokzya.itch.io/fluxor
AppSupportURL=https://github.com/Vistores/Fluxor/issues
VersionInfoVersion={#Version}
VersionInfoCopyright=Copyright (c) 2026 Dokzya_dev
DefaultDirName={autopf}\Fluxor
DefaultGroupName=Fluxor
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
OutputDir=..\artifacts\release
OutputBaseFilename=Fluxor-Setup-v{#ShortVersion}
SetupIconFile=..\Fluxor.App\FluxorStudio.ico
UninstallDisplayIcon={app}\Studio\Fluxor.App.exe
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\Studio\*"; DestDir: "{app}\Studio"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Fluxor"; Filename: "{app}\Studio\Fluxor.App.exe"; WorkingDir: "{app}\Studio"
Name: "{autodesktop}\Fluxor"; Filename: "{app}\Studio\Fluxor.App.exe"; WorkingDir: "{app}\Studio"; Tasks: desktopicon

[Run]
Filename: "{app}\Studio\Fluxor.App.exe"; Description: "{cm:LaunchProgram,Fluxor}"; Flags: nowait postinstall skipifsilent
