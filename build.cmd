@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
  echo.
  echo BUILD FAILED ^(exit code %RC%^)
  pause
  exit /b %RC%
)
echo.
echo BUILD OK
exit /b 0
