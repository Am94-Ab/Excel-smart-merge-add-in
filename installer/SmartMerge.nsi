; مثبّت الدمج الذكي. البناء: installer/build.sh
Unicode true
SetCompressor /SOLID lzma
ManifestDPIAware true
ManifestSupportedOS all
RequestExecutionLevel user          ; تثبيت للمستخدم الحالي دون صلاحيات مدير

!include MUI2.nsh
!include LogicLib.nsh
!include x64.nsh
!include WordFunc.nsh

!define VERSION   "2.1.0"
!define CLSID     "{7B1E3C52-5C0B-4D0E-9E57-2A6D1F0C8A41}"   ; يطابق Connect.cs
!define PROGID    "SmartMerge.AddIn"
!define ASSEMBLY  "SmartMerge, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"
!define ADDIN     "Software\Microsoft\Office\Excel\Addins\${PROGID}"
!define ARP       "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmartMerge"
!define NET45     378389
!ifndef XLCLASS
  !define XLCLASS "XLMAIN"            ; صنف نافذة Excel. يُستبدل في الاختبار فقط
!endif

Name "$(AppName)"
!ifndef OUTPUT
  !define OUTPUT "SmartMerge-Setup.exe"
!endif
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\SmartMerge"
BrandingText "Smart Merge ${VERSION}"
ShowInstDetails nevershow
ShowUninstDetails nevershow

!define MUI_ICON "SmartMerge.ico"
!define MUI_UNICON "SmartMerge.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "side.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP_STRETCH AspectFitHeight
!define MUI_CUSTOMFUNCTION_GUIINIT CheckSystem     ; بعد تثبيت اللغة المختارة، لا في .onInit
!define MUI_LANGDLL_REGISTRY_ROOT HKCU
!define MUI_LANGDLL_REGISTRY_KEY "Software\SmartMerge"
!define MUI_LANGDLL_REGISTRY_VALUENAME "SetupLanguage"
!define MUI_LANGDLL_ALLLANGUAGES

!define MUI_WELCOMEPAGE_TITLE "$(WelcomeTitle)"
!define MUI_WELCOMEPAGE_TEXT "$(WelcomeText)"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE WelcomeLeave
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "$(FinishTitle)"
!define MUI_FINISHPAGE_TEXT "$(FinishText)"
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "$(OpenDemo)"
!define MUI_FINISHPAGE_RUN_FUNCTION OpenDemoFile
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\Guide.html"
!define MUI_FINISHPAGE_SHOWREADME_TEXT "$(OpenGuide)"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Arabic"
!insertmacro MUI_LANGUAGE "English"

LangString AppName ${LANG_ARABIC} "الدمج الذكي"
LangString AppName ${LANG_ENGLISH} "Smart Merge"
LangString WelcomeTitle ${LANG_ARABIC} "تثبيت الدمج الذكي ${VERSION}‏"
LangString WelcomeTitle ${LANG_ENGLISH} "Install Smart Merge ${VERSION} for Excel"
LangString WelcomeText ${LANG_ARABIC} "إضافة لبرنامج إكسل تدمج جدولين أو تكشف التكرار، حتى لو اختلفت كتابة الأسماء.‏$\r$\n‏$\r$\nأغلق إكسل قبل المتابعة. لا يحتاج التثبيت إلى صلاحيات مدير، وإن كانت لديك نسخة سابقة فستُحدَّث وتبقى قراراتك المحفوظة.‏"
LangString WelcomeText ${LANG_ENGLISH} "An add-in that joins two tables or finds duplicates, even when names are written differently.$\r$\n$\r$\nClose Excel before you continue. No administrator rights are needed. An earlier version is updated, and your saved decisions are kept."
LangString FinishTitle ${LANG_ARABIC} "اكتمل التثبيت‏"
LangString FinishTitle ${LANG_ENGLISH} "Smart Merge is installed"
LangString FinishText ${LANG_ARABIC} "افتح إكسل، ثم تبويب «بيانات». ستجد زري «دمج ذكي» و«تحديث النتيجة» في آخر الشريط.‏"
LangString FinishText ${LANG_ENGLISH} "Open Excel and go to the Data tab. Smart Merge and Refresh result are at the end of the ribbon."
LangString OpenDemo ${LANG_ARABIC} "افتح الملف التجريبي في إكسل‏"
LangString OpenDemo ${LANG_ENGLISH} "Open the demo file in Excel"
LangString OpenGuide ${LANG_ARABIC} "اعرض دليل الاستخدام‏"
LangString OpenGuide ${LANG_ENGLISH} "Show the guide (Arabic)"
LangString ExcelOpen ${LANG_ARABIC} "برنامج إكسل مفتوح. احفظ عملك وأغلقه، ثم اضغط «إعادة المحاولة».‏"
LangString ExcelOpen ${LANG_ENGLISH} "Excel is open. Save your work, close it, then press Retry."
LangString NeedNet ${LANG_ARABIC} "يلزم ‎.NET Framework 4.5 أو أحدث. ثبّته من موقع مايكروسوفت ثم أعد المحاولة.‏"
LangString NeedNet ${LANG_ENGLISH} ".NET Framework 4.5 or later is required. Install it from Microsoft, then try again."
LangString NoExcel ${LANG_ARABIC} "لم أجد إكسل على هذا الحاسوب. هل تتابع التثبيت؟‏"
LangString NoExcel ${LANG_ENGLISH} "Excel was not found on this computer. Continue anyway?"
LangString RegFailed ${LANG_ARABIC} "تعذر تسجيل الإضافة في سجل ويندوز. لم يكتمل التثبيت.‏"
LangString RegFailed ${LANG_ENGLISH} "The add-in could not be registered in the Windows registry. Installation did not finish."
LangString DropData ${LANG_ARABIC} "هل تريد أيضًا حذف قراراتك المحفوظة والقاموس؟‏"
LangString DropData ${LANG_ENGLISH} "Also delete your saved decisions and dictionary?"
LangString DemoLink ${LANG_ARABIC} "ملف تجريبي"
LangString DemoLink ${LANG_ENGLISH} "Demo file"
LangString GuideLink ${LANG_ARABIC} "دليل الاستخدام"
LangString GuideLink ${LANG_ENGLISH} "Guide"

VIProductVersion "${VERSION}.0"
VIFileVersion "${VERSION}.0"
VIAddVersionKey /LANG=${LANG_ENGLISH} "ProductName" "Smart Merge"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileDescription" "Smart Merge for Excel - Setup"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "LegalCopyright" ""

; ---- فحوص قبل البدء ----

Function .onInit
  !insertmacro MUI_LANGDLL_DISPLAY
  ${If} ${Silent}
    Call CheckSystem
  ${EndIf}
FunctionEnd

Function CheckSystem
  StrCpy $1 0
  ${If} ${RunningX64}
    SetRegView 64
    ReadRegDWORD $1 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
    SetRegView 32
  ${EndIf}
  ${If} $1 == ""
  ${OrIf} $1 == 0
    ReadRegDWORD $1 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${EndIf}
  ${If} $1 == ""
  ${OrIf} $1 < ${NET45}
    MessageBox MB_OK|MB_ICONSTOP "$(NeedNet)" /SD IDOK
    SetErrorLevel 3
    Quit
  ${EndIf}
  ReadRegStr $1 HKCR "Excel.Application\CLSID" ""
  ${If} $1 == ""
    MessageBox MB_YESNO|MB_ICONQUESTION "$(NoExcel)" /SD IDYES IDYES +2
    Quit
  ${EndIf}
FunctionEnd

Function WelcomeLeave
  retry:
  FindWindow $0 "${XLCLASS}"
  ${If} $0 <> 0
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(ExcelOpen)" /SD IDCANCEL IDRETRY retry
    Abort
  ${EndIf}
FunctionEnd

; ---- التسجيل ----

!macro WriteServer KEY
  WriteRegStr HKCU "${KEY}" "Class" "SmartMerge.Connect"
  WriteRegStr HKCU "${KEY}" "Assembly" "${ASSEMBLY}"
  WriteRegStr HKCU "${KEY}" "RuntimeVersion" "v4.0.30319"
  WriteRegStr HKCU "${KEY}" "CodeBase" "$R0"
!macroend

!macro RegisterView
  WriteRegStr HKCU "Software\Classes\CLSID\${CLSID}" "" "${PROGID}"
  WriteRegStr HKCU "Software\Classes\CLSID\${CLSID}\ProgId" "" "${PROGID}"
  WriteRegStr HKCU "Software\Classes\CLSID\${CLSID}\Implemented Categories\{62C8FE65-4EBB-45E7-B440-6E39B2CDBF29}" "" ""
  WriteRegStr HKCU "Software\Classes\CLSID\${CLSID}\InprocServer32" "" "mscoree.dll"
  WriteRegStr HKCU "Software\Classes\CLSID\${CLSID}\InprocServer32" "ThreadingModel" "Both"
  !insertmacro WriteServer "Software\Classes\CLSID\${CLSID}\InprocServer32"
  !insertmacro WriteServer "Software\Classes\CLSID\${CLSID}\InprocServer32\1.0.0.0"
!macroend

Section "-Main"
  SetOutPath "$INSTDIR"
  File "..\SmartMerge.dll"
  File "SmartMerge.ico"
  File "Guide.html"
  SetOutPath "$INSTDIR\Samples"
  SetOverwrite off                  ; لا نمحو تعديلات المستخدم على الملف التجريبي
  File "..\demo.xlsx"
  File "..\demo-import.csv"
  SetOverwrite on

  ${WordReplace} "$INSTDIR\SmartMerge.dll" "\" "/" "+" $R0
  StrCpy $R0 "file:///$R0"
  ClearErrors
  SetRegView 32                     ; Excel بنسخة 32 بت
  !insertmacro RegisterView
  ${If} ${RunningX64}
    SetRegView 64                   ; Excel بنسخة 64 بت
    !insertmacro RegisterView
  ${EndIf}
  WriteRegStr HKCU "Software\Classes\${PROGID}" "" "Smart Merge"
  WriteRegStr HKCU "Software\Classes\${PROGID}\CLSID" "" "${CLSID}"
  WriteRegStr HKCU "${ADDIN}" "FriendlyName" "Smart Merge"
  WriteRegStr HKCU "${ADDIN}" "Description" "Join two tables, even when names are written differently"
  WriteRegDWORD HKCU "${ADDIN}" "LoadBehavior" 3
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "$(RegFailed)" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}

  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${ARP}" "DisplayName" "$(AppName) ${VERSION}"
  WriteRegStr HKCU "${ARP}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${ARP}" "DisplayIcon" "$INSTDIR\SmartMerge.ico"
  WriteRegStr HKCU "${ARP}" "Publisher" "Smart Merge"
  WriteRegStr HKCU "${ARP}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${ARP}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${ARP}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${ARP}" "NoModify" 1
  WriteRegDWORD HKCU "${ARP}" "NoRepair" 1
  SectionGetSize 0 $0
  WriteRegDWORD HKCU "${ARP}" "EstimatedSize" $0

  RMDir /r "$SMPROGRAMS\Smart Merge"
  CreateDirectory "$SMPROGRAMS\Smart Merge"
  CreateShortcut "$SMPROGRAMS\Smart Merge\$(DemoLink).lnk" "$INSTDIR\Samples\demo.xlsx"
  CreateShortcut "$SMPROGRAMS\Smart Merge\$(GuideLink).lnk" "$INSTDIR\Guide.html"
SectionEnd

Function OpenDemoFile
  ExecShell "open" "$INSTDIR\Samples\demo.xlsx"
FunctionEnd

; ---- الإزالة ----

Function un.onInit
  !insertmacro MUI_UNGETLANGUAGE
  retry:
  FindWindow $0 "${XLCLASS}"
  ${If} $0 <> 0
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(ExcelOpen)" /SD IDCANCEL IDRETRY retry
    SetErrorLevel 4
    Quit
  ${EndIf}
FunctionEnd

Section "Uninstall"
  DeleteRegKey HKCU "${ADDIN}"
  DeleteRegKey HKCU "Software\Classes\${PROGID}"
  SetRegView 32
  DeleteRegKey HKCU "Software\Classes\CLSID\${CLSID}"
  ${If} ${RunningX64}
    SetRegView 64
    DeleteRegKey HKCU "Software\Classes\CLSID\${CLSID}"
  ${EndIf}
  DeleteRegKey HKCU "${ARP}"
  DeleteRegKey HKCU "Software\SmartMerge"      ; لغة المثبّت فقط
  RMDir /r "$SMPROGRAMS\Smart Merge"
  Delete "$INSTDIR\SmartMerge.dll"
  Delete "$INSTDIR\SmartMerge.ico"
  Delete "$INSTDIR\Guide.html"
  Delete "$INSTDIR\Samples\demo.xlsx"
  Delete "$INSTDIR\Samples\demo-import.csv"
  RMDir "$INSTDIR\Samples"
  Delete "$INSTDIR\Uninstall.exe"
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "$(DropData)" /SD IDNO IDNO keep
    Delete "$INSTDIR\decisions.tsv"
    Delete "$INSTDIR\words.tsv"
    Delete "$INSTDIR\language.txt"
  keep:
  RMDir "$INSTDIR"
SectionEnd
