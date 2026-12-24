@echo off
rem Rebuilds SmartMerge.dll from src with the C# compiler that ships with Windows. Nothing to install.
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /optimize+ /warn:4 /target:library /out:SmartMerge.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /recurse:src\*.cs
if errorlevel 1 (echo Build failed.) else (echo Built SmartMerge.dll. Now run install.cmd.)
pause
