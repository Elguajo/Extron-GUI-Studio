@echo off
setlocal

set "studio_pwsh=%~dp0..\..\..\TOOLS\powershell\pwsh.exe"
if exist "%studio_pwsh%" goto run

set "studio_pwsh=%ProgramFiles%\PowerShell\7\pwsh.exe"
if exist "%studio_pwsh%" goto run

where pwsh.exe >nul 2>&1
if errorlevel 1 (
    echo PowerShell 7 was not found. Install it or place it in the sibling TOOLS\powershell directory. 1>&2
    exit /b 1
)
set "studio_pwsh=pwsh.exe"

:run
"%studio_pwsh%" -NoLogo -NoProfile -File "%~dp0build.ps1" %*
exit /b %errorlevel%
