!pragma codepage 65001
Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"

!ifndef APP_VERSION
  !define APP_VERSION "0.2.0"
!endif
!define APP_NAME "MindMazand"
!define APP_EXE "MindMazand.exe"

Name "${APP_NAME}"
Caption "نصب MindMazand"
OutFile "Output\MindMazand-Setup-${APP_VERSION}-Windows81-x64.exe"
InstallDir "$PROGRAMFILES64\MindMazand"
InstallDirRegKey HKLM "Software\MindMazand" "InstallDir"
RequestExecutionLevel admin
SetCompressor /SOLID zlib
SetDatablockOptimize on
CRCCheck on
ShowInstDetails show
ManifestDPIAware true
BrandingText "MindMazand"
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey "ProductName" "MindMazand"
VIAddVersionKey "FileDescription" "MindMazand Windows 8.1 x64 Offline Installer"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2026 MindMazand"
VIAddVersionKey "CompanyName" "MindMazand"

!define MUI_ICON "..\assets\brand\mindmazand.ico"
!define MUI_UNICON "..\assets\brand\mindmazand.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "..\assets\brand\mindmazand-wizard.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "..\assets\brand\mindmazand-wizard.bmp"
!define MUI_FONT "Tahoma"
!define MUI_FONTSIZE 9
!define MUI_ABORTWARNING
!define MUI_LANGDLL_ALWAYSSHOW
!define MUI_LANGDLL_REGISTRY_ROOT HKCU
!define MUI_LANGDLL_REGISTRY_KEY "Software\MindMazand"
!define MUI_LANGDLL_REGISTRY_VALUENAME "Installer Language"
!define MUI_WELCOMEPAGE_TITLE "به نصب MindMazand خوش آمدید"
!define MUI_WELCOMEPAGE_TEXT "نرم‌افزار مدیریت عملیات بازرگانی مازند برای ویندوز ۶۴ بیتی نصب می‌شود. ثبت قبض باسکول، نگهداری اطلاعات طرف حساب‌ها و بررسی اسناد از میز کار در دسترس است. داده‌های مجموعه در حساب کاربر ویندوز نگهداری می‌شوند."
!define MUI_COMPONENTSPAGE_TEXT_TOP "اجزای نصب را انتخاب کنید. فایل اصلی برنامه الزامی است."
!define MUI_DIRECTORYPAGE_TEXT_TOP "محل نصب برنامه را انتخاب کنید. داده‌های کاری در مسیر مستقل کاربر باقی می‌مانند."
!define MUI_FINISHPAGE_TITLE "نصب MindMazand کامل شد"
!define MUI_FINISHPAGE_TEXT "MindMazand نصب شد. برای استفاده، برنامه را از منوی Start اجرا کنید. در صورت درخواست نصب .NET Framework، راه‌اندازی مجدد ویندوز را انجام دهید."

!insertmacro MUI_PAGE_WELCOME
!define MUI_LICENSEPAGE_TEXT_TOP "این برنامه از قلم وزیرمتن و نصب‌کنندهٔ NSIS استفاده می‌کند. متن مجوز قلم در ادامه آمده است. نسخهٔ هر دو مجوز در پوشهٔ Licenses نصب می‌شود."
!insertmacro MUI_PAGE_LICENSE "..\\assets\\brand\\OFL.txt"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Farsi"
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP|MB_OK "MindMazand فقط روی Windows 64-bit نصب می‌شود."
    Abort
  ${EndIf}
  SetRegView 64
  SetShellVarContext all
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Function un.onInit
  SetRegView 64
  SetShellVarContext all
FunctionEnd

Section "MindMazand" SEC_MAIN
  SectionIn RO
  SetRegView 64
  ClearErrors
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} ${Errors}
    StrCpy $0 0
  ${EndIf}

  ${If} $0 < 528040
    DetailPrint "در حال نصب پیش‌نیاز Microsoft .NET Framework 4.8 به‌صورت آفلاین..."
    SetOutPath "$PLUGINSDIR"
    File "prerequisites\NDP48-x86-x64-AllOS-ENU.exe"
    StrCpy $2 0
    ExecWait '"$PLUGINSDIR\NDP48-x86-x64-AllOS-ENU.exe" /q /norestart' $1
    ${If} $1 == 3010
      SetRebootFlag true
      StrCpy $2 1
    ${ElseIf} $1 == 1641
      SetRebootFlag true
      StrCpy $2 1
    ${ElseIf} $1 != 0
      MessageBox MB_ICONSTOP|MB_OK "نصب .NET Framework 4.8 موفق نبود. کد خطا: $1"
      Abort
    ${EndIf}
    ${If} $2 == 0
      ClearErrors
      ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
      ${If} ${Errors}
        StrCpy $0 0
      ${EndIf}
      ${If} $0 < 528040
        MessageBox MB_ICONSTOP|MB_OK "نسخه مورد نیاز .NET Framework 4.8 نصب نشده است. Windows Update و KB2919355 را بررسی کنید."
        Abort
      ${EndIf}
    ${EndIf}
  ${EndIf}

  SetOutPath "$INSTDIR"
  File /r "..\src\Mazandasht.Desktop\bin\Release\net48\*.*"

  SetOutPath "$INSTDIR\Documentation"
  File "..\README.md"
  File "..\docs\MINDMAZAND_WINDOWS81_RELEASE.md"
  File "README_INSTALL_FA.md"
  File "ACCEPTANCE_CHECKLIST_WINDOWS81_FA.md"

  SetOutPath "$INSTDIR\Templates"
  File /r "..\templates\*.*"

  SetOutPath "$INSTDIR\Licenses"
  File "..\assets\brand\OFL.txt"
  File "..\assets\brand\NSIS-COPYING.txt"

  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\MindMazand"
  CreateShortCut "$SMPROGRAMS\MindMazand\MindMazand.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
  CreateShortCut "$SMPROGRAMS\MindMazand\Uninstall.lnk" "$INSTDIR\Uninstall.exe"

  WriteRegStr HKLM "Software\MindMazand" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand" "DisplayName" "MindMazand"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand" "Publisher" "MindMazand"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand" "DisplayIcon" "$INSTDIR\${APP_EXE}"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand" "NoModify" 1
  WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand" "NoRepair" 1
SectionEnd

Section /o "میانبر روی دسکتاپ" SEC_DESKTOP
  CreateShortCut "$DESKTOP\MindMazand.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
SectionEnd

Section "Uninstall"
  Delete "$SMPROGRAMS\MindMazand\MindMazand.lnk"
  Delete "$SMPROGRAMS\MindMazand\Uninstall.lnk"
  RMDir "$SMPROGRAMS\MindMazand"
  Delete "$DESKTOP\MindMazand.lnk"
  DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindMazand"
  DeleteRegKey HKLM "Software\MindMazand"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir /r "$INSTDIR"
  ; Deliberately preserve %LocalAppData%\Mazandasht database and user backups.
SectionEnd
