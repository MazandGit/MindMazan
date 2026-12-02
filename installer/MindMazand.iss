#define AppName "MindMazand"
#ifndef AppVersion
  #define AppVersion "0.2.0"
#endif
#define AppExeName "MindMazand.exe"
[Setup]
AppId={{7A5D4B37-7D6B-4F53-91AA-6A9F2D7B1C41}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=MindMazand
DefaultDirName={autopf}\MindMazand
DefaultGroupName=MindMazand
OutputDir=Output
OutputBaseFilename=MindMazand-Setup-{#AppVersion}-Windows81-x64
SetupIconFile=..\assets\brand\mindmazand.ico
WizardImageFile=..\assets\brand\mindmazand-wizard.bmp
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=6.3.9600
PrivilegesRequired=admin
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\MindMazand.exe
SetupLogging=yes
CloseApplications=yes
RestartApplications=no
UsePreviousAppDir=yes
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
[Files]
Source: "..\src\Mazandasht.Desktop\bin\Release\net48\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "prerequisites\NDP48-x86-x64-AllOS-ENU.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall
Source: "..\assets\brand\OFL.txt"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\docs\MINDMAZAND_WINDOWS81_RELEASE.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "README_INSTALL_FA.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\templates\*"; DestDir: "{app}\Templates"; Flags: ignoreversion recursesubdirs createallsubdirs
[InstallDelete]
Type: files; Name: "{app}\Mazandasht.exe"
[Icons]
Name: "{group}\MindMazand"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\MindMazand"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon
[Run]
Filename: "{tmp}\NDP48-x86-x64-AllOS-ENU.exe"; Parameters: "/q /norestart"; StatusMsg: "Installing Microsoft .NET Framework 4.8 offline prerequisite..."; Flags: waituntilterminated runhidden; Check: not IsDotNet48Installed
Filename: "{app}\{#AppExeName}"; Description: "Launch MindMazand"; Flags: nowait postinstall skipifsilent
[Code]
function IsDotNet48Installed: Boolean;
var ReleaseValue: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseValue)
    and (ReleaseValue >= 528040);
end;
function InitializeSetup(): Boolean;
begin
  Result := IsWin64;
  if not Result then MsgBox('MindMazand فقط برای Windows 64-bit طراحی شده است.', mbCriticalError, MB_OK);
end;
