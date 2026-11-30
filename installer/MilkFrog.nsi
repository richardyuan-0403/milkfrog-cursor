Unicode true
RequestExecutionLevel user
ManifestDPIAware true
ManifestSupportedOS Win10
SetCompressor /SOLID lzma
SetDatablockOptimize on
CRCCheck force
Name "奶蛙鼠标指针"
Caption "奶蛙鼠标指针"
!ifndef PACKAGE_OUTFILE
  !define PACKAGE_OUTFILE "..\dist\MilkFrogCursor-Setup.exe"
!endif
OutFile "${PACKAGE_OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\MilkFrogCursor"
Icon "..\assets\MilkFrog.ico"
UninstallIcon "..\assets\MilkFrog.ico"
VIProductVersion "1.4.0.0"
VIAddVersionKey /LANG=2052 "ProductName" "奶蛙鼠标指针"
VIAddVersionKey /LANG=2052 "FileDescription" "奶蛙鼠标指针 · 一键安装与恢复"
VIAddVersionKey /LANG=2052 "FileVersion" "1.4.0"
VIAddVersionKey /LANG=2052 "ProductVersion" "1.4.0"
VIAddVersionKey /LANG=2052 "LegalCopyright" "图片来源于小红书博主 @豆冻球，本项目开源已获原作者授权。"
AutoCloseWindow true
ShowInstDetails nevershow
ShowUninstDetails nevershow
UninstallCaption "卸载奶蛙鼠标指针"
UninstallText "卸载奶蛙鼠标指针和甩动放大。如果正在使用本包的指针，将恢复安装前的外观。"
Page instfiles
UninstPage uninstConfirm
UninstPage instfiles
LoadLanguageFile "${NSISDIR}\Contrib\Language files\SimpChinese.nlf"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "WinVer.nsh"
!include "x64.nsh"
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\MilkFrog.ShakeLocator"
Var Gate
Var Style
Var Shake

!macro Locations
  SetShellVarContext current
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\MilkFrogCursor"
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
!macroend
!macro LockSetup
  System::Call 'kernel32::CreateMutexW(p0,i1,w "Local\MilkFrog.PointerSetup.Action")p.r0 ?e'
  Pop $1
  StrCpy $Gate $0
  ${If} $0 == 0
  ${OrIf} $1 == 183
    SetErrorLevel 1618
    Quit
  ${EndIf}
!macroend

Function .onInit
  !insertmacro Locations
  ${IfNot} ${AtLeastWin10}
    IfSilent +2
    MessageBox MB_OK|MB_ICONINFORMATION "此应用需要 Windows 10 或更高版本。"
    SetErrorLevel 1150
    Quit
  ${EndIf}
  IfSilent install openUI
  openUI:
    SetSilent silent
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File /oname=PointerUI.exe "..\build\payload\MilkFrogApp.exe"
    ClearErrors
    ExecWait '"$PLUGINSDIR\PointerUI.exe" --setup "$EXEPATH"' $0
    IfErrors 0 +2
    StrCpy $0 1
    SetErrorLevel $0
    Quit
  install:
    !insertmacro LockSetup
    StrCpy $Style "frog"
    StrCpy $Shake "previous"
    ${GetParameters} $0
    ClearErrors
    ${GetOptions} $0 "/KEEPSTYLE" $1
    IfErrors +2
    StrCpy $Style "keep"
    ClearErrors
    ${GetOptions} $0 "/SHAKEOFF" $1
    IfErrors +2
    StrCpy $Shake "off"
    ClearErrors
    ${GetOptions} $0 "/SHAKEON" $1
    IfErrors +2
    StrCpy $Shake "on"
    ClearErrors
FunctionEnd

Section "Install"
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File /oname=ConfigUI.exe "..\build\payload\MilkFrogApp.exe"
  ClearErrors
  ExecWait '"$PLUGINSDIR\ConfigUI.exe" --prepare' $0
  IfErrors failed
  StrCmp $0 0 +2
  Goto failed
  SetOverwrite on
  ClearErrors
  SetOutPath "$INSTDIR"
  File "..\build\payload\MilkFrogApp.exe"
  File "..\build\payload\MilkFrogLocator.exe"
  File /oname=LICENSE.txt "..\LICENSE"
  File "..\NOTICE.txt"
  SetOutPath "$INSTDIR\Cursors"
  File "..\assets\cursors\*.cur"
  IfErrors rollback
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\奶蛙鼠标指针"
  CreateShortcut "$SMPROGRAMS\奶蛙鼠标指针\奶蛙鼠标指针.lnk" "$INSTDIR\MilkFrogApp.exe"
  CreateShortcut "$SMPROGRAMS\奶蛙鼠标指针\开启甩动放大.lnk" "$INSTDIR\MilkFrogApp.exe" "--shake on"
  CreateShortcut "$SMPROGRAMS\奶蛙鼠标指针\关闭甩动放大.lnk" "$INSTDIR\MilkFrogApp.exe" "--shake off"
  WriteRegStr HKCU "${ARP}" "DisplayName" "奶蛙鼠标指针"
  WriteRegStr HKCU "${ARP}" "DisplayVersion" "1.4.0"
  WriteRegStr HKCU "${ARP}" "DisplayIcon" "$INSTDIR\MilkFrogApp.exe,0"
  WriteRegStr HKCU "${ARP}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${ARP}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${ARP}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${ARP}" "NoModify" 1
  WriteRegDWORD HKCU "${ARP}" "NoRepair" 1
  IfErrors rollback
  ExecWait '"$INSTDIR\MilkFrogApp.exe" --configure $Style $Shake' $0
  IfErrors rollback
  StrCmp $0 0 done rollback
  rollback:
    ExecWait '"$PLUGINSDIR\ConfigUI.exe" --recover' $1
  failed:
    SetErrorLevel 1
    Quit
  done:
    SetErrorLevel 0
SectionEnd

Function un.onInit
  !insertmacro Locations
  !insertmacro LockSetup
FunctionEnd

!macro DeleteCursor role
  Delete "$INSTDIR\Cursors\${role}.cur"
!macroend
Section "Uninstall"
  ExecWait '"$INSTDIR\MilkFrogApp.exe" --unconfigure' $0
  IfErrors unfailed
  StrCmp $0 0 unfiles unfailed
  unfailed:
    IfSilent +2
    MessageBox MB_OK|MB_ICONEXCLAMATION "未能完成卸载。请关闭指针管理窗口后重试。"
    SetErrorLevel 1
    Quit
  unfiles:
  Delete "$SMPROGRAMS\奶蛙鼠标指针\奶蛙鼠标指针.lnk"
  Delete "$SMPROGRAMS\奶蛙鼠标指针\开启甩动放大.lnk"
  Delete "$SMPROGRAMS\奶蛙鼠标指针\关闭甩动放大.lnk"
  RMDir "$SMPROGRAMS\奶蛙鼠标指针"
  !insertmacro DeleteCursor Arrow
  !insertmacro DeleteCursor Help
  !insertmacro DeleteCursor AppStarting
  !insertmacro DeleteCursor Wait
  !insertmacro DeleteCursor Crosshair
  !insertmacro DeleteCursor IBeam
  !insertmacro DeleteCursor NWPen
  !insertmacro DeleteCursor No
  !insertmacro DeleteCursor SizeNS
  !insertmacro DeleteCursor SizeWE
  !insertmacro DeleteCursor SizeNWSE
  !insertmacro DeleteCursor SizeNESW
  !insertmacro DeleteCursor SizeAll
  !insertmacro DeleteCursor UpArrow
  !insertmacro DeleteCursor Hand
  !insertmacro DeleteCursor Pin
  !insertmacro DeleteCursor Person
  RMDir "$INSTDIR\Cursors"
  Delete "$INSTDIR\MilkFrogApp.exe"
  Delete "$INSTDIR\MilkFrogLocator.exe"
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\NOTICE.txt"
  Delete "$INSTDIR\Uninstall.exe"
  SetOutPath "$TEMP"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${ARP}"
  SetErrorLevel 0
SectionEnd
