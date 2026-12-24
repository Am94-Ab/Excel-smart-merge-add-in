@echo off
setlocal
title Smart Merge - uninstall
set "ID={7B1E3C52-5C0B-4D0E-9E57-2A6D1F0C8A41}"
set "PROG=SmartMerge.AddIn"

tasklist /fi "imagename eq EXCEL.EXE" 2>nul | find /i "EXCEL.EXE" >nul
if not errorlevel 1 (
  echo Excel is open. Close it, then run uninstall.cmd again.
  echo.
  pause
  exit /b 1
)

reg delete "HKCU\Software\Microsoft\Office\Excel\Addins\%PROG%" /f >nul 2>nul
reg delete "HKCU\Software\Classes\%PROG%" /f >nul 2>nul
reg delete "HKCU\Software\Classes\CLSID\%ID%" /f /reg:64 >nul 2>nul
reg delete "HKCU\Software\Classes\CLSID\%ID%" /f /reg:32 >nul 2>nul
del /q "%LOCALAPPDATA%\SmartMerge\SmartMerge.dll" >nul 2>nul

echo Smart Merge is removed.
echo Your saved review decisions are still in "%LOCALAPPDATA%\SmartMerge". Delete that folder if you do not need them.
echo.
pause
