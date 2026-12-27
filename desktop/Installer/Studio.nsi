Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"

!define APP_NAME "Extron GUI Studio"
!define APP_EXE "Extron.Studio.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Extron GUI Studio"
!include "${PAYLOAD_MANIFEST}"

Name "${APP_NAME}"
OutFile "${SETUP_OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\${APP_NAME}"
InstallDirRegKey HKCU "${UNINSTALL_KEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
ShowInstDetails show
ShowUninstDetails show
VIProductVersion "${PRODUCT_VERSION}"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "FileDescription" "${APP_NAME} Setup"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "FileVersion" "${PRODUCT_VERSION}"
VIAddVersionKey "LegalCopyright" "Extron GUI Studio contributors"

!define MUI_ICON "${ICON_PATH}"
!define MUI_UNICON "${ICON_PATH}"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_NODESC
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Russian"

LangString CoreSection ${LANG_ENGLISH} "Extron GUI Studio"
LangString CoreSection ${LANG_RUSSIAN} "Extron GUI Studio"
LangString DesktopSection ${LANG_ENGLISH} "Desktop shortcut"
LangString DesktopSection ${LANG_RUSSIAN} "Ярлык на рабочем столе"
LangString CloseStudio ${LANG_ENGLISH} "Close Extron GUI Studio before continuing."
LangString CloseStudio ${LANG_RUSSIAN} "Закройте Extron GUI Studio перед продолжением."
LangString UnsupportedOS ${LANG_ENGLISH} "Extron GUI Studio requires Windows x64."
LangString UnsupportedOS ${LANG_RUSSIAN} "Extron GUI Studio требует Windows x64."
LangString InstallFailed ${LANG_ENGLISH} "Installation could not be completed."
LangString InstallFailed ${LANG_RUSSIAN} "Не удалось завершить установку."
LangString UninstallFailed ${LANG_ENGLISH} "Some program files could not be removed. Close Studio and try again."
LangString UninstallFailed ${LANG_RUSSIAN} "Не удалось удалить некоторые файлы программы. Закройте Studio и повторите попытку."

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "$(UnsupportedOS)" /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  SetShellVarContext current
  Call CheckStudioClosed
FunctionEnd

Function CheckStudioClosed
  retry:
    FindWindow $0 "" "${APP_NAME}"
    ${If} $0 != 0
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(CloseStudio)" /SD IDCANCEL IDRETRY retry
      Abort
    ${EndIf}
FunctionEnd

Section "$(CoreSection)" SEC_CORE
  SectionIn RO
  Call CheckStudioClosed
  ; An installed version owns its own file list. Let it remove obsolete program files before an update.
  ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "InstallLocation"
  ${If} $0 == $INSTDIR
  ${AndIf} ${FileExists} "$INSTDIR\Uninstall.exe"
    ExecWait '"$INSTDIR\Uninstall.exe" /S _?=$INSTDIR' $1
    ${If} $1 != 0
      Abort "$(InstallFailed)"
    ${EndIf}
  ${EndIf}

  ClearErrors
  !insertmacro InstallPayload
  IfErrors 0 +2
  Abort "$(InstallFailed)"

  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortCut "$SMPROGRAMS\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "Extron GUI Studio contributors"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "EstimatedSize" ${ESTIMATED_KB}
SectionEnd

Section "$(DesktopSection)" SEC_DESKTOP
  SetOutPath "$INSTDIR"
  CreateShortCut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
SectionEnd

Function un.onInit
  SetRegView 64
  SetShellVarContext current
  retry:
    FindWindow $0 "" "${APP_NAME}"
    ${If} $0 != 0
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(CloseStudio)" /SD IDCANCEL IDRETRY retry
      Abort
    ${EndIf}
FunctionEnd

Section "Uninstall"
  SetOutPath "$TEMP"
  ClearErrors
  !insertmacro RemovePayloadFiles
  IfErrors 0 +2
  Abort "$(UninstallFailed)"

  Delete "$SMPROGRAMS\${APP_NAME}.lnk"
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$INSTDIR\Uninstall.exe"
  !insertmacro RemovePayloadDirectories
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
SectionEnd
