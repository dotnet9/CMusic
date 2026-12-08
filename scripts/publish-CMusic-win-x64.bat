@echo off
rem Publish CMusic for Windows x64 (self-contained; no installer).
rem Double-click to run. Extra arguments are forwarded to publish-CMusic.ps1.
rem Example: publish-CMusic-win-x64.bat -Version 1.2.3
setlocal
set "SCRIPT_DIR=%~dp0"

echo [CMusic] Publishing win-x64...
where pwsh >nul 2>nul && (set "PS=pwsh") || (set "PS=powershell")
%PS% -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%publish-CMusic.ps1" -RuntimeIdentifier win-x64 %*
set "EXITCODE=%ERRORLEVEL%"

if not "%EXITCODE%"=="0" (
    echo.
    echo [FAILED] CMusic publish exit code %EXITCODE%
) else (
    echo.
    echo [OK] Publish output: repo root\artifacts\publish\win-x64\CMusic\
)
pause
exit /b %EXITCODE%
