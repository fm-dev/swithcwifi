; -*- coding: utf-8 -*-
Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 32

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"

!ifndef AppVersion
  !error "Specify AppVersion, SourceDir, OutputDir, IconPath and EstimatedSize via makensis /D."
!endif

!define AppName "WiFi Switcher"
!define AppExe "WiFiSwitcher.exe"
!define AppKey "Software\WiFiSwitcher"
!define UninstallKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\WiFiSwitcher"

Name "${AppName} ${AppVersion}"
OutFile "${OutputDir}\WiFiSwitcher-${AppVersion}-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\WiFiSwitcher"
InstallDirRegKey HKCU "${AppKey}" "InstallDir"
BrandingText "WiFi Switcher"
ShowInstDetails show
ShowUninstDetails show

VIProductVersion "${AppVersion}.0"
VIAddVersionKey /LANG=1033 "ProductName" "${AppName}"
VIAddVersionKey /LANG=1033 "ProductVersion" "${AppVersion}"
VIAddVersionKey /LANG=1033 "FileVersion" "${AppVersion}"
VIAddVersionKey /LANG=1033 "FileDescription" "WiFi Switcher Setup"
VIAddVersionKey /LANG=1033 "LegalCopyright" ""

!define MUI_ICON "${IconPath}"
!define MUI_UNICON "${IconPath}"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${AppExe}"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "Indonesian"
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  SetShellVarContext current
  SetRegView 64
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "WiFi Switcher memerlukan Windows x64." /SD IDOK
    SetErrorLevel 2
    Quit
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "WiFi Switcher memerlukan Windows 10 atau Windows 11." /SD IDOK
    SetErrorLevel 2
    Quit
  ${EndIf}
FunctionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
FunctionEnd

!macro RequireClosed Prefix
Function ${Prefix}RequireClosed
  IfFileExists "$INSTDIR\${AppExe}" 0 done
  ClearErrors
  FileOpen $0 "$INSTDIR\${AppExe}" a
  IfErrors locked
  FileClose $0
  Goto done
locked:
  MessageBox MB_OK|MB_ICONEXCLAMATION "Tutup WiFi Switcher melalui tray > Keluar, lalu jalankan installer/uninstaller kembali. Periksa juga izin folder instalasi." /SD IDOK
  SetErrorLevel 2
  Abort
done:
FunctionEnd
!macroend
!insertmacro RequireClosed ""
!insertmacro RequireClosed "un."

Section "WiFi Switcher (wajib)" Core
  SectionIn RO
  Call RequireClosed
  SetOutPath "$INSTDIR"
  File "${SourceDir}\${AppExe}"
  File "${SourceDir}\README.txt"
  File "${SourceDir}\RELEASE-NOTES.md"
  File "${SourceDir}\DOTNET-LICENSE.txt"
  File "${SourceDir}\DOTNET-THIRD-PARTY-NOTICES.txt"
  File "${SourceDir}\WINDOWSDESKTOP-LICENSE.txt"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\WiFi Switcher"
  CreateShortcut "$SMPROGRAMS\WiFi Switcher\WiFi Switcher.lnk" "$INSTDIR\${AppExe}"
  CreateShortcut "$SMPROGRAMS\WiFi Switcher\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${AppKey}" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${UninstallKey}" "DisplayName" "${AppName}"
  WriteRegStr HKCU "${UninstallKey}" "DisplayVersion" "${AppVersion}"
  WriteRegStr HKCU "${UninstallKey}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UninstallKey}" "DisplayIcon" "$INSTDIR\${AppExe}"
  WriteRegStr HKCU "${UninstallKey}" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
  WriteRegStr HKCU "${UninstallKey}" "QuietUninstallString" '$\"$INSTDIR\Uninstall.exe$\" /S'
  WriteRegDWORD HKCU "${UninstallKey}" "EstimatedSize" ${EstimatedSize}
  WriteRegDWORD HKCU "${UninstallKey}" "NoModify" 1
  WriteRegDWORD HKCU "${UninstallKey}" "NoRepair" 1
SectionEnd

Section /o "Shortcut desktop" Desktop
  CreateShortcut "$DESKTOP\WiFi Switcher.lnk" "$INSTDIR\${AppExe}"
SectionEnd

Section "Uninstall"
  Call un.RequireClosed
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "WiFiSwitcher"
  ${If} $0 == '$\"$INSTDIR\${AppExe}$\"'
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "WiFiSwitcher"
  ${EndIf}
  Delete "$SMPROGRAMS\WiFi Switcher\WiFi Switcher.lnk"
  Delete "$SMPROGRAMS\WiFi Switcher\Uninstall.lnk"
  RMDir "$SMPROGRAMS\WiFi Switcher"
  Delete "$DESKTOP\WiFi Switcher.lnk"
  DeleteRegKey HKCU "${UninstallKey}"
  DeleteRegValue HKCU "${AppKey}" "InstallDir"
  DeleteRegKey /ifempty HKCU "${AppKey}"
  Delete "$INSTDIR\${AppExe}"
  Delete "$INSTDIR\README.txt"
  Delete "$INSTDIR\RELEASE-NOTES.md"
  Delete "$INSTDIR\DOTNET-LICENSE.txt"
  Delete "$INSTDIR\DOTNET-THIRD-PARTY-NOTICES.txt"
  Delete "$INSTDIR\WINDOWSDESKTOP-LICENSE.txt"
  Delete "$INSTDIR\Uninstall.exe"
  ; Remove only known application files; keep settings and unrelated user files.
  RMDir "$INSTDIR"
SectionEnd
