@echo off
cd /d "%~dp0"
setlocal
set "compiler=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%compiler%" /nologo /reference:System.Security.dll /win32icon:src\MatePC.ico /target:winexe /out:MatePC-1.0-RC1.exe src\*.cs || exit /b 1
if /i "%~1"=="--compile-only" exit /b 0
"%compiler%" /nologo /out:tests\Checks.exe src\Link.cs src\Bridge.cs src\Keyboard.cs src\AudioPacket.cs tests\Checks.cs tests\AudioTests.cs || exit /b 1
tests\Checks.exe
exit /b %errorlevel%













