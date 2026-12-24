@echo off
setlocal
title Smart Merge - install
set "SRC=%~dp0SmartMerge.dll"
set "DIR=%LOCALAPPDATA%\SmartMerge"
set "DST=%DIR%\SmartMerge.dll"
set "ID={7B1E3C52-5C0B-4D0E-9E57-2A6D1F0C8A41}"
set "PROG=SmartMerge.AddIn"
set "ASM=SmartMerge, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"

if not exist "%SRC%" (
  echo SmartMerge.dll was not found next to this file.
  echo From a source copy: run build.cmd first. From a ZIP: extract all of it to a folder.
  goto :fail
)

tasklist /fi "imagename eq EXCEL.EXE" 2>nul | find /i "EXCEL.EXE" >nul
if not errorlevel 1 (
  echo Excel is open. Save your work, close Excel, then run install.cmd again.
  goto :fail
)

if not exist "%DIR%" mkdir "%DIR%"
copy /y "%SRC%" "%DST%" >nul
if errorlevel 1 (
  echo Could not copy to "%DIR%".
  goto :fail
)

rem Windows marks downloaded files as untrusted and .NET then refuses to load them.
powershell -NoProfile -Command "Unblock-File -LiteralPath $env:DST" >nul 2>nul

rem Per-user registration: no administrator rights. 64 and 32 cover both Excel editions.
set "URL=file:///%DST:\=/%"
reg add "HKCU\Software\Classes\%PROG%" /ve /d "Smart Merge" /f >nul
reg add "HKCU\Software\Classes\%PROG%\CLSID" /ve /d "%ID%" /f >nul
for %%V in (64 32) do call :register %%V

set "ADD=HKCU\Software\Microsoft\Office\Excel\Addins\%PROG%"
reg add "%ADD%" /v FriendlyName /d "Smart Merge" /f >nul
reg add "%ADD%" /v Description /d "Join two tables, even when names are written differently" /f >nul
reg add "%ADD%" /v LoadBehavior /t REG_DWORD /d 3 /f >nul
if errorlevel 1 (
  echo Could not write to the registry.
  goto :fail
)

echo.
echo Smart Merge is installed.
echo Open Excel, go to the Data tab, and look for "Smart Merge" at the end of the ribbon.
echo.
pause
exit /b 0

:register
set "KEY=HKCU\Software\Classes\CLSID\%ID%"
reg add "%KEY%" /ve /d "%PROG%" /f /reg:%1 >nul 2>nul
reg add "%KEY%\ProgId" /ve /d "%PROG%" /f /reg:%1 >nul 2>nul
reg add "%KEY%\Implemented Categories\{62C8FE65-4EBB-45E7-B440-6E39B2CDBF29}" /f /reg:%1 >nul 2>nul
for %%K in ("%KEY%\InprocServer32" "%KEY%\InprocServer32\1.0.0.0") do (
  reg add %%K /v Class /d "SmartMerge.Connect" /f /reg:%1 >nul 2>nul
  reg add %%K /v Assembly /d "%ASM%" /f /reg:%1 >nul 2>nul
  reg add %%K /v RuntimeVersion /d "v4.0.30319" /f /reg:%1 >nul 2>nul
  reg add %%K /v CodeBase /d "%URL%" /f /reg:%1 >nul 2>nul
)
reg add "%KEY%\InprocServer32" /ve /d "mscoree.dll" /f /reg:%1 >nul 2>nul
reg add "%KEY%\InprocServer32" /v ThreadingModel /d "Both" /f /reg:%1 >nul 2>nul
exit /b 0

:fail
echo.
pause
exit /b 1
