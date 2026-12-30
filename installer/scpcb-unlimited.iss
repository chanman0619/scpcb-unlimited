; SCP - Containment Breach Unlimited - all-in-one installer (Inno Setup 6).
; Build with installer/build-installer.ps1 (exports the game first).
;
; Installed layout (the game finds everything next to itself):
;   {app}\SCPCBUnlimited.exe, .pck          the game (Godot 4.7 export)
;   {app}\data_ScpcbD_windows_x86_64\       the .NET runtime and game code (self-contained, nothing else to install)
;   {app}\assets\                           Unlimited's own files read from disk (annex textures, sounds, credits)
;   {app}\SCP - Containment Breach v1.3.11\ the original game's data (CC BY-SA 3.0, Undertow Games), minus its exe/dlls
; Saves and settings go to %APPDATA%\Godot\app_userdata\SCPCB-D, so they survive reinstalls.
; No admin rights needed: it installs per user.

#define AppName "SCP - Containment Breach Unlimited"
#define AppVersion "0.27.2"
#define AppExe "SCPCBUnlimited.exe"
#define Stage "..\build\stage"

[Setup]
AppId={{A6C2E8F1-3B47-4D9A-9E21-5C0F7B8D4E63}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=SCP - Containment Breach Unlimited
AppPublisherURL=https://github.com/chanman0619/scpcb-unlimited
DefaultDirName={autopf}\SCP Containment Breach Unlimited
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\build\installer
OutputBaseFilename=SCPCB-Unlimited-Setup-{#AppVersion}
SetupIconFile=..\game\assets\icon.ico
UninstallDisplayIcon={app}\assets\icon.ico
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
LicenseFile=license.txt

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "{#Stage}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Stage}\SCPCBUnlimited.pck"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Stage}\data_ScpcbD_windows_x86_64\*"; DestDir: "{app}\data_ScpcbD_windows_x86_64"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Stage}\assets\*"; DestDir: "{app}\assets"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Stage}\SCP - Containment Breach v1.3.11\*"; DestDir: "{app}\SCP - Containment Breach v1.3.11"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "license.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; IconFilename: "{app}\assets\icon.ico"
Name: "{group}\Check for updates"; Filename: "{app}\{#AppExe}"; Parameters: "-- --update"; WorkingDir: "{app}"; IconFilename: "{app}\assets\icon.ico"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; IconFilename: "{app}\assets\icon.ico"; Tasks: desktopicon

[Run]
; the textures made ready for the graphics card now, or the first game does it as it runs (3 GB more memory, a slower start). An update only does the new ones
Filename: "{app}\{#AppExe}"; Parameters: "--headless -- --fill-textures"; WorkingDir: "{app}"; StatusMsg: "Preparing the textures (up to a few minutes on older PCs)..."; Flags: runhidden runasoriginaluser
Filename: "{app}\{#AppExe}"; Description: "Play {#AppName}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
; the in-game updater runs this setup with /SILENT /RELAUNCH=1: start the new version when it is done
Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Flags: nowait runasoriginaluser; Check: Relaunch

[Code]
function Relaunch: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;
