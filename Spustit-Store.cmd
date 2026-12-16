@echo off
setlocal
set "STORE_DIR=%~dp0dist\windows-v2"
if not exist "%STORE_DIR%\JirkaStore.exe" (
    echo Jirka Store is missing. Run build.ps1 first.
    exit /b 1
)
start "" /D "%STORE_DIR%" "%STORE_DIR%\JirkaStore.exe" %*
