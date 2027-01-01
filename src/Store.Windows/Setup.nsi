Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WordFunc.nsh"
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\JirkaHub"
!define Target "$LOCALAPPDATA\Programs\JirkaHub"
!define MUI_ICON "..\..\assets\store.ico"
!define MUI_UNICON "..\..\assets\store.ico"
Name "Jirka Hub"
BrandingText "Jirkas-prog"
OutFile "..\..\dist\windows-v2\JirkaHub-Setup.exe"
InstallDir "${Target}"
VIProductVersion "${Version}.0"
VIAddVersionKey "ProductName" "Jirka Hub"
VIAddVersionKey "FileDescription" "Jirka Hub Setup"
VIAddVersionKey "ProductVersion" "${Version}"
VIAddVersionKey "FileVersion" "${Version}"
VIAddVersionKey "CompanyName" "Jirkas-prog"
VIAddVersionKey "LegalCopyright" "Jirkas-prog"
!define MUI_WELCOMEPAGE_TEXT "$(Welcome)"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\JirkaStore.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Czech"
LangString Welcome ${LANG_ENGLISH} "Install Jirka Hub for your Windows account and add it to Start.$\r$\n$\r$\nYour library, favorites and settings will be kept. Close Jirka Hub before continuing."
LangString Welcome ${LANG_CZECH} "Průvodce nainstaluje Jirka Hub pro váš účet a přidá ho do nabídky Start.$\r$\n$\r$\nKnihovna, oblíbené položky a nastavení zůstanou zachované. Než budete pokračovat, zavřete Jirka Hub."
LangString Failed ${LANG_ENGLISH} "Could not install Jirka Hub. Close the program and check the installation folder."
LangString Failed ${LANG_CZECH} "Instalace Jirka Hub se nezdařila. Zavřete program a zkontrolujte složku instalace."
LangString Newer ${LANG_ENGLISH} "A newer version of Jirka Hub is installed."
LangString Newer ${LANG_CZECH} "V počítači je novější verze Jirka Hub."
LangString Busy ${LANG_ENGLISH} "Close Jirka Hub and try again."
LangString Busy ${LANG_CZECH} "Zavřete Jirka Hub a zkuste to znovu."

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Jirka Hub — Windows x64" /SD IDOK
    Abort
  ${EndIf}
  ReadRegStr $0 HKCU "${ARP}" "DisplayVersion"
  ${VersionCompare} "$0" "${Version}" $1
  ${If} $1 == 1
    MessageBox MB_ICONSTOP "$(Newer)" /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Section
  SetShellVarContext current
  StrCpy $INSTDIR "${Target}"
  SetOutPath "$INSTDIR"
  SetOverwrite try
  IfFileExists "$INSTDIR\JirkaStore.new" failedNoFile
  ClearErrors
  File /oname=JirkaStore.new "..\..\dist\windows-v2\JirkaStore.exe"
  IfErrors failed
  IfFileExists "$INSTDIR\JirkaStore.old" failed
  IfFileExists "$INSTDIR\JirkaStore.exe" 0 activate
  Rename "$INSTDIR\JirkaStore.exe" "$INSTDIR\JirkaStore.old"
  IfErrors failed
activate:
  Rename "$INSTDIR\JirkaStore.new" "$INSTDIR\JirkaStore.exe"
  IfErrors rollback
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortCut "$SMPROGRAMS\Jirka Hub.lnk" "$INSTDIR\JirkaStore.exe" "" "$INSTDIR\JirkaStore.exe" 0
  WriteRegStr HKCU "${ARP}" "DisplayName" "Jirka Hub"
  WriteRegStr HKCU "${ARP}" "DisplayVersion" "${Version}"
  WriteRegStr HKCU "${ARP}" "Publisher" "Jirkas-prog"
  WriteRegStr HKCU "${ARP}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${ARP}" "DisplayIcon" '"$INSTDIR\JirkaStore.exe",0'
  WriteRegStr HKCU "${ARP}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${ARP}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${ARP}" "NoModify" 1
  WriteRegDWORD HKCU "${ARP}" "NoRepair" 1
  WriteRegDWORD HKCU "${ARP}" "EstimatedSize" ${SizeKB}
  IfErrors rollbackNew
  Delete "$INSTDIR\JirkaStore.old"
  Goto done
rollbackNew:
  Delete "$INSTDIR\JirkaStore.exe"
rollback:
  Rename "$INSTDIR\JirkaStore.old" "$INSTDIR\JirkaStore.exe"
failed:
  Delete "$INSTDIR\JirkaStore.new"
failedNoFile:
  MessageBox MB_ICONSTOP "$(Failed)" /SD IDOK
  SetErrorLevel 1
  Abort
done:
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  ReadRegStr $0 HKCU "${ARP}" "InstallLocation"
  StrCmp $0 "${Target}" 0 invalid
  StrCmp $INSTDIR "${Target}" 0 invalid
  ClearErrors
  IfFileExists "$INSTDIR\JirkaStore.exe" 0 shortcuts
  Delete "$INSTDIR\JirkaStore.exe"
  IfErrors busy
shortcuts:
  Delete "$SMPROGRAMS\Jirka Hub.lnk"
  Delete "$INSTDIR\Uninstall.exe"
  DeleteRegKey HKCU "${ARP}"
  RMDir "$INSTDIR"
  Goto finished
busy:
  MessageBox MB_ICONSTOP "$(Busy)" /SD IDOK
invalid:
  SetErrorLevel 1
  Abort
finished:
SectionEnd