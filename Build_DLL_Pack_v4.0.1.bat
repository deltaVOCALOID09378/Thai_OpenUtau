@echo off
setlocal EnableExtensions EnableDelayedExpansion

REM ============================================================================
REM Date         : 21/12/2026 (B.E. 2569 / A.D. 2026)
REM File Name    : Build_DLL_Pack_v4.0.1.bat
REM Version      : 1.0
REM Author Credit: Made And Checked By DELTA SYNTH & Gemini AI
REM Description  : Builds Release DLLs for Thai OpenUtau v4.0.1 and packs them
REM                into a ready-to-use ZIP archive with full build logging.
REM ============================================================================

set "PROJECT_ROOT=%~dp0"
if "%PROJECT_ROOT:~-1%"=="\" set "PROJECT_ROOT=%PROJECT_ROOT:~0,-1%"

if not exist "%PROJECT_ROOT%\Thai OpenUtau.sln" (
    if exist "D:\Program Developing\Thai_OpenUtau\Thai OpenUtau.sln" (
        set "PROJECT_ROOT=D:\Program Developing\Thai_OpenUtau"
    ) else (
        echo [ERROR] Thai OpenUtau.sln not found. Place this script inside your project root.
        pause
        exit /b 1
    )
)

set "LOG_DIR=%PROJECT_ROOT%\Build_Logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"
set "LOG_FILE=%LOG_DIR%\Build_DLL_Pack_v4.0.1.log"
set "OUT_STAGE=%PROJECT_ROOT%\Publish\DLL_Pack_v4.0.1"
set "OUT_ZIP=%PROJECT_ROOT%\Thai_OpenUtau_v4.0.1_DLL_Pack.zip"
set "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0"

echo [INFO] Starting Thai OpenUtau v4.0.1 DLL Pack build... > "%LOG_FILE%"
echo [INFO] Project Root: %PROJECT_ROOT% >> "%LOG_FILE%"
echo [INFO] Project Root: %PROJECT_ROOT%

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [ERROR] dotnet SDK not found in PATH. Install .NET 10.0 SDK first. >> "%LOG_FILE%"
    echo [ERROR] dotnet SDK not found in PATH. Install .NET 10.0 SDK first.
    pause
    exit /b 1
)

dotnet --version >> "%LOG_FILE%" 2>&1

if exist "%OUT_STAGE%" rmdir /s /q "%OUT_STAGE%"
mkdir "%OUT_STAGE%"

echo [INFO] Building OpenUtau (Release)...
echo [INFO] Building OpenUtau (Release)... >> "%LOG_FILE%"
dotnet build "%PROJECT_ROOT%\OpenUtau\OpenUtau.csproj" -c Release -o "%OUT_STAGE%" --no-incremental >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [ERROR] OpenUtau build failed. Check log: %LOG_FILE%
    echo [ERROR] OpenUtau build failed. >> "%LOG_FILE%"
    pause
    exit /b 1
)

echo [INFO] Building OpenUtau.Plugin.Builtin (Release)...
echo [INFO] Building OpenUtau.Plugin.Builtin (Release)... >> "%LOG_FILE%"
dotnet build "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\OpenUtau.Plugin.Builtin.csproj" -c Release -o "%OUT_STAGE%" --no-incremental >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [ERROR] OpenUtau.Plugin.Builtin build failed. Check log: %LOG_FILE%
    echo [ERROR] OpenUtau.Plugin.Builtin build failed. >> "%LOG_FILE%"
    pause
    exit /b 1
)

if exist "%OUT_ZIP%" del /f /q "%OUT_ZIP%"

echo [INFO] Packaging DLLs to %OUT_ZIP%...
echo [INFO] Packaging DLLs to %OUT_ZIP%... >> "%LOG_FILE%"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -Path '%OUT_STAGE%\*' -DestinationPath '%OUT_ZIP%' -Force" >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [ERROR] Failed to create ZIP archive. Check log: %LOG_FILE%
    echo [ERROR] Failed to create ZIP archive. >> "%LOG_FILE%"
    pause
    exit /b 1
)

echo [OK] DLL Pack ready: %OUT_ZIP%
echo [OK] Build Log: %LOG_FILE%
echo [OK] DLL Pack ready: %OUT_ZIP% >> "%LOG_FILE%"
pause
exit /b 0
