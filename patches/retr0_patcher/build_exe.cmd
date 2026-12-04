@echo off
rem Project RETR0 - build "RETR0 APK patcher.exe" with the C# compiler that ships with Windows (.NET Framework 4.x).
rem Usage: build_exe.cmd [output.exe]     default: "RETR0 APK patcher.exe" in this folder.
rem The exe runs retr0_patcher.py with Python; keep it next to retr0_patcher.py or next to the patches folder.
setlocal
set "HERE=%~dp0"
set "OUT=%~1"
if "%OUT%"=="" set "OUT=%HERE%RETR0 APK patcher.exe"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" ( echo C# compiler not found: .NET Framework 4.x is part of Windows 10/11 & exit /b 1 )
"%CSC%" /nologo /target:winexe /optimize+ /out:"%OUT%" ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  "%HERE%RETR0Patcher.cs"
if errorlevel 1 ( echo BUILD FAILED & exit /b 1 )
echo built: %OUT%
endlocal
