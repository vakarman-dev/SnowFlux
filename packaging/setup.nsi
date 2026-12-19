!if /FileExists "${NSISDIR}\Stubs\zlib_solid-amd64-unicode"
Target amd64-unicode
!else
Unicode true
!endif
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "LogicLib.nsh"
!define VERSION "0.1.0"
!define UNINSTALL "Software\Microsoft\Windows\CurrentVersion\Uninstall\SnowFlux"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"

Name "SnowFlux"
OutFile "..\artifacts\SnowFlux-Setup.exe"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\SnowFlux"
SetCompressor /SOLID zlib
ShowInstDetails nevershow
ShowUninstDetails nevershow
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "SnowFlux"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "SnowFlux Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "SnowFlux contributors"

!define MUI_ICON "..\assets\app.ico"
!define MUI_UNICON "..\assets\app.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\SnowFlux.exe"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Russian"

LangString Running ${LANG_ENGLISH} "Exit SnowFlux from the notification area first."
LangString Running ${LANG_RUSSIAN} "Сначала закройте SnowFlux через меню в трее."
LangString Unsupported ${LANG_ENGLISH} "SnowFlux requires Windows 10 or later (x64)."
LangString Unsupported ${LANG_RUSSIAN} "Для SnowFlux требуется Windows 10 или новее (x64)."

!macro CheckRunning
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\SnowFlux.Desktop") p.r0'
    ${If} $0 != 0
        System::Call 'kernel32::CloseHandle(p r0)'
        MessageBox MB_OK|MB_ICONEXCLAMATION "$(Running)" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
!macroend

Function .onInit
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_OK|MB_ICONSTOP "$(Unsupported)" /SD IDOK
        Abort
    ${EndIf}
    !insertmacro CheckRunning
FunctionEnd

Function un.onInit
    !insertmacro CheckRunning
FunctionEnd

Section
    SetShellVarContext current
    SetOutPath "$INSTDIR"
    File "..\artifacts\publish\SnowFlux.exe"
    File "..\artifacts\THIRD-PARTY-NOTICES.txt"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\SnowFlux.lnk" "$INSTDIR\SnowFlux.exe"
    WriteRegStr HKCU "${UNINSTALL}" "DisplayName" "SnowFlux"
    WriteRegStr HKCU "${UNINSTALL}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${UNINSTALL}" "Publisher" "SnowFlux"
    WriteRegStr HKCU "${UNINSTALL}" "DisplayIcon" "$INSTDIR\SnowFlux.exe"
    WriteRegStr HKCU "${UNINSTALL}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UNINSTALL}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${UNINSTALL}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD HKCU "${UNINSTALL}" "NoModify" 1
    WriteRegDWORD HKCU "${UNINSTALL}" "NoRepair" 1
SectionEnd

Section "Uninstall"
    SetShellVarContext current
    ReadRegStr $0 HKCU "${RUN}" "SnowFlux"
    ${If} $0 == '"$INSTDIR\SnowFlux.exe" --tray'
        DeleteRegValue HKCU "${RUN}" "SnowFlux"
    ${EndIf}
    DeleteRegKey HKCU "${UNINSTALL}"
    Delete "$SMPROGRAMS\SnowFlux.lnk"
    Delete "$INSTDIR\SnowFlux.exe"
    Delete "$INSTDIR\THIRD-PARTY-NOTICES.txt"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
SectionEnd
