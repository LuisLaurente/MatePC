@echo off
setlocal
cd /d "%~dp0"
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:AudioProbe.exe AudioProbe.cs || exit /b 1
AudioProbe.exe
exit /b %errorlevel%
