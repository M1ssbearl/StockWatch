@echo off
setlocal
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" -Test -Package
if errorlevel 1 (
    echo Build failed.
    pause
    exit /b 1
)
echo Ready in the dist folder.
pause
