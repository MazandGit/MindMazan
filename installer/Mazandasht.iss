#define AppName "MAZANDASHT"
#ifndef AppVersion
  #define AppVersion "0.1.0-foundation"
#endif
#define AppExeName "Mazandasht.exe"

[Setup]
AppId={{7A5D4B37-7D6B-4F53-91AA-6A9F2D7B1C41}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=MAZANDASHT
DefaultDirName={autopf}\MAZANDASHT
DefaultGroupName=MAZANDASHT
OutputDir=Output
OutputBaseFilename=MAZANDASHT-Setup-{#AppVersion}-x64
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=6.3.9600
PrivilegesRequired=admin
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
DisableWelcomePage=no
DisableProgramGroupPage=yes
LicenseFile=license-fa.txt
WizardImageFile=wizard.bmp
WizardSmallImageFile=mark.bmp
UninstallDisplayIcon={app}\{#AppExeName}
SetupLogging=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "persian"; MessagesFile: "compiler:Default.isl,Persian.isl"

[Tasks]
Name: "desktopicon"; Description: "ایجاد میان‌بر روی میز کار"; GroupDescription: "میان‌برها"; Flags: unchecked

[Files]
Source: "..\src\Mazandasht.Desktop\bin\Release\net48\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "prerequisites\NDP48-x86-x64-AllOS-ENU.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall

[Icons]
Name: "{group}\MAZANDASHT"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\MAZANDASHT"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\NDP48-x86-x64-AllOS-ENU.exe"; Parameters: "/q /norestart"; StatusMsg: "در حال نصب پیش‌نیاز دات‌نت ۴٫۸…"; Flags: waituntilterminated runhidden; Check: not IsDotNet48Installed
Filename: "{app}\{#AppExeName}"; Description: "اجرای مازندشت"; Flags: nowait postinstall skipifsilent

[Code]
function IsDotNet48Installed: Boolean;
var
  ReleaseValue: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseValue)
    and (ReleaseValue >= 528040);
end;

function InitializeSetup(): Boolean;
begin
  Result := IsWin64;
  if not Result then
    MsgBox('این نسخه فقط برای Windows 64-bit طراحی شده است.', mbCriticalError, MB_OK);
end;
