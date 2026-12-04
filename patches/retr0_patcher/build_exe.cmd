@echo off
rem Project RETR0 - build "RETR0 APK patcher.exe" with the C# compiler that ships with Windows (.NET Framework 4.x).
rem Usage: build_exe.cmd [output.exe]     default: "RETR0 APK patcher.exe" in this folder.
rem The patch scripts (retr0_patcher.py, ..\store_grant_patch, ..\retr0_link) are built into the exe, so it also
rem works on its own; scripts found next to the exe (or in patches\ beside it) are used first.
setlocal
set "HERE=%~dp0"
set "P=%HERE%.."
set "OUT=%~1"
if "%OUT%"=="" set "OUT=%HERE%RETR0 APK patcher.exe"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" ( echo C# compiler not found: .NET Framework 4.x is part of Windows 10/11 & exit /b 1 )
set "R="
set "BAD="
for %%F in (
  retr0_patcher\retr0_patcher.py
  store_grant_patch\build_patch.py store_grant_patch\store_grant_patch.S store_grant_patch\store_grant_patch32.S
  store_grant_patch\retr0_redirect.c store_grant_patch\cave.ld store_grant_patch\cave32.ld
  retr0_link\build_link.py retr0_link\src\com\retr0\Redirect.java retr0_link\src\com\retr0\Link.java
  retr0_link\src\com\retr0\Catalog.java
) do call :addres %%F
if defined BAD exit /b 1
"%CSC%" /nologo /target:winexe /optimize+ /out:"%OUT%" ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  %R% "%HERE%RETR0Patcher.cs"
if errorlevel 1 ( echo BUILD FAILED & exit /b 1 )
echo built: %OUT%
endlocal
exit /b 0

:addres
if not exist "%P%\%~1" ( echo missing patch file: %P%\%~1 & set "BAD=1" & exit /b 1 )
set "N=%~1"
set "N=patches/%N:\=/%"
set R=%R% /resource:"%P%\%~1",%N%
exit /b 0
