@echo off
setlocal
powershell.exe -NoProfile -File "%~dp0build.ps1" %*
set "result=%errorlevel%"
if not "%result%"=="0" echo Build failed. Check the messages above.
if "%~1"=="" pause
exit /b %result%
