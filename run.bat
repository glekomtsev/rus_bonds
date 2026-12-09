@echo off
setlocal
cd /d "%~dp0"

if not exist "MosBondScreener.exe" (
    echo Building MosBondScreener.exe...
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
    if errorlevel 1 (
        echo Build failed.
        pause
        exit /b 1
    )
)

start "" "%~dp0MosBondScreener.exe"
endlocal
