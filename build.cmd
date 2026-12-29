@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
"%CSC%" /nologo /optimize+ /target:winexe /win32icon:SmartCapture.ico /out:SmartCapture.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll SmartCapture.cs || exit /b 1
"%CSC%" /nologo /out:Tests.exe /r:SmartCapture.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll Tests.cs || exit /b 1
Tests.exe
exit /b %errorlevel%
