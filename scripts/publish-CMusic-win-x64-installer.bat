@echo off
rem Build the CMusic win-x64 installer and portable ZIP, both with SHA-256 checksums.
rem Requires .NET SDK 11 and Inno Setup 6.
rem Extra arguments are forwarded to package-CMusic-windows.ps1.
rem Example: publish-CMusic-win-x64-installer.bat -InnoSetupCompiler "C:\Tools\Inno Setup 6\ISCC.exe"
setlocal
set "SCRIPT_DIR=%~dp0"

echo [CMusic] Building win-x64 installer and portable ZIP...
where pwsh >nul 2>nul && (set "PS=pwsh") || (set "PS=powershell")
%PS% -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%package-CMusic-windows.ps1" %*
set "EXITCODE=%ERRORLEVEL%"

if not "%EXITCODE%"=="0" (
    echo.
    echo [FAILED] CMusic package build exit code %EXITCODE%
) else (
    echo.
    echo [OK] Installer, portable ZIP and SHA-256 files: repo root\artifacts\release\
)
pause
exit /b %EXITCODE%
