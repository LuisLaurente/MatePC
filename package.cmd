@echo off
setlocal
cd /d "%~dp0"
call build.cmd --compile-only || exit /b 1
set "compiler=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist installer\obj mkdir installer\obj
copy /y MatePC-1.0-RC1.exe installer\obj\MatePC.exe >nul || exit /b 1
copy /y README.md installer\obj\README.md >nul || exit /b 1
"%compiler%" /nologo /out:installer\obj\Package.exe installer\Package.cs src\Release.cs || exit /b 1
pushd installer\obj
Package.exe
set "result=%errorlevel%"
popd
if not "%result%"=="0" exit /b %result%
"%compiler%" /nologo /reference:System.Security.dll /target:winexe /win32icon:src\MatePC.ico /resource:installer\obj\MatePC.msi,MatePC.msi /out:MatePC-Setup-1.0-RC1.exe installer\Setup.cs src\Release.cs src\UserData.cs src\PairStore.cs || exit /b 1
echo MatePC-Setup-1.0-RC1.exe
