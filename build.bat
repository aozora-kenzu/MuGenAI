@echo off
setlocal EnableExtensions

set "ROOT_DIR=%~dp0"
set "NO_PAUSE=0"

:parse_args
if "%~1"=="" goto done_args
if /I "%~1"=="--no-pause" set "NO_PAUSE=1"
shift
goto parse_args
:done_args

echo ============================================================
echo  MuGenAI Portable Builder ^(win-x64 Single-File^)
echo ============================================================
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT_DIR%scripts\publish.ps1"
if errorlevel 1 (
    echo.
    echo [ERROR] Build or tests failed! Check the messages above.
    if "%NO_PAUSE%"=="0" pause
    exit /b 1
)

echo.
echo [OK] MuGenAI portable release is ready in dist\win-x64\
if "%NO_PAUSE%"=="0" pause
exit /b 0
