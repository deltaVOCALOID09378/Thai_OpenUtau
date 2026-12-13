@echo off
:: ========================================================================
:: Date         : 30/11/2026 (B.E. 2569 / A.D. 2026)
:: File Name    : Start-The-Program.bat
:: Version      : 2.3
:: Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by DELTA SYNTH ]
:: File Location: Start-The-Program.bat
:: Description  : Smart application launcher for Thai OpenUtau supporting standalone root,
::                Publish, All Rendered File, and Release/Debug build directories.
::                v2.3: Added hybrid .NET deployment validation (hostfxr vs runtimeconfig)
::                and .NET 8.x RollForward=Minor protection to prevent .NET prompt / .NET 11 crash.
:: ========================================================================
setlocal enabledelayedexpansion
title Starting Thai_OpenUtau...
chcp 65001 >nul

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

set "LOG_DIR=%ROOT_DIR%\Logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" 2>nul
set "LOG_FILE=%LOG_DIR%\Start-The-Program.log"

set "APP_EXE="
set "APP_DIR="
set "HYBRID_BROKEN=0"

:: Check Direct Standalone Root (Priority 0)
call :CheckTarget "%ROOT_DIR%"
if defined APP_EXE goto :launch

:: Check Publish (Self-Contained Release - Priority 1)
call :CheckTarget "%ROOT_DIR%\Publish"
if defined APP_EXE goto :launch

:: Check All Rendered File
call :CheckTarget "%ROOT_DIR%\All Rendered File"
if defined APP_EXE goto :launch

:: Search Release builds dynamically across any .NET version (net8.0, net9.0, net10.0, etc.)
for /d %%D in ("%ROOT_DIR%\OpenUtau\bin\Release\net*-windows") do (
    if not defined APP_EXE call :CheckTarget "%%~D"
)
if defined APP_EXE goto :launch

for /d %%D in ("%ROOT_DIR%\OpenUtau\bin\Release\net*") do (
    if not defined APP_EXE call :CheckTarget "%%~D"
)
if defined APP_EXE goto :launch

:: Search Debug builds
for /d %%D in ("%ROOT_DIR%\OpenUtau\bin\Debug\net*-windows") do (
    if not defined APP_EXE call :CheckTarget "%%~D"
)
if defined APP_EXE goto :launch

for /d %%D in ("%ROOT_DIR%\OpenUtau\bin\Debug\net*") do (
    if not defined APP_EXE call :CheckTarget "%%~D"
)
if defined APP_EXE goto :launch

if "%HYBRID_BROKEN%"=="1" (
    echo [ERROR] Found OpenUtau.exe, but .NET deployment files are mismatched ^(hybrid hostfxr/runtimeconfig^).
    echo [INFO] Please run Compile_Full_Program.bat or Install-File.bat to rebuild a clean package.
    echo [%DATE% %TIME%] [ERROR] Launch aborted: only broken hybrid deployment found in "%ROOT_DIR%". >> "%LOG_FILE%"
) else (
    echo [ERROR] OpenUtau executable not found.
    echo [INFO] Please run Install-File.bat first to build the program.
    echo [%DATE% %TIME%] [ERROR] OpenUtau.exe not found in "%ROOT_DIR%". >> "%LOG_FILE%"
)
pause
exit /b 1

:launch
:: Prevent framework-dependent builds from rolling forward unexpectedly when .NET 10 Desktop runtime is present
if not exist "%APP_DIR%\hostfxr.dll" (
    if not defined DOTNET_ROLL_FORWARD (
        dotnet --list-runtimes 2>nul | findstr /b /c:"Microsoft.WindowsDesktop.App 10." >nul 2>&1
        if !errorlevel! equ 0 (
            set "DOTNET_ROLL_FORWARD=Minor"
            echo [%DATE% %TIME%] [INFO] Pinned DOTNET_ROLL_FORWARD=Minor ^(.NET 10.x runtime detected^). >> "%LOG_FILE%"
        )
    )
)
echo [INFO] Launching Thai OpenUtau: "%APP_EXE%"
echo [%DATE% %TIME%] [INFO] Launching "%APP_EXE%" >> "%LOG_FILE%"
cd /d "%APP_DIR%"
if "%~1"=="" (
    start "" "%APP_EXE%"
) else (
    start "" "%APP_EXE%" "%~1"
)
exit /b 0

:CheckTarget
set "CANDIDATE_DIR=%~1"
if not exist "%CANDIDATE_DIR%\OpenUtau.exe" exit /b 1
if not exist "%CANDIDATE_DIR%\OpenUtau.dll" (
    echo [WARNING] Skipped "%CANDIDATE_DIR%": missing OpenUtau.dll.
    echo [%DATE% %TIME%] [WARNING] Skipped "%CANDIDATE_DIR%": missing OpenUtau.dll. >> "%LOG_FILE%"
    set "HYBRID_BROKEN=1"
    exit /b 1
)
if not exist "%CANDIDATE_DIR%\OpenUtau.runtimeconfig.json" (
    echo [WARNING] Skipped "%CANDIDATE_DIR%": missing OpenUtau.runtimeconfig.json.
    echo [%DATE% %TIME%] [WARNING] Skipped "%CANDIDATE_DIR%": missing OpenUtau.runtimeconfig.json. >> "%LOG_FILE%"
    set "HYBRID_BROKEN=1"
    exit /b 1
)
if exist "%CANDIDATE_DIR%\hostfxr.dll" (
    if not exist "%CANDIDATE_DIR%\shared" (
        findstr /c:"includedFrameworks" "%CANDIDATE_DIR%\OpenUtau.runtimeconfig.json" >nul 2>&1
        if !errorlevel! neq 0 (
            echo [WARNING] Skipped broken hybrid .NET folder "%CANDIDATE_DIR%" ^(hostfxr.dll without includedFrameworks^).
            echo [%DATE% %TIME%] [WARNING] Skipped broken hybrid .NET folder "%CANDIDATE_DIR%" ^(hostfxr.dll without includedFrameworks^). >> "%LOG_FILE%"
            set "HYBRID_BROKEN=1"
            exit /b 1
        )
    )
)
set "APP_EXE=%CANDIDATE_DIR%\OpenUtau.exe"
set "APP_DIR=%CANDIDATE_DIR%"
exit /b 0
