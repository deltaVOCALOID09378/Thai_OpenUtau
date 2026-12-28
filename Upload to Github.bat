@echo off
setlocal enabledelayedexpansion

:: ============================================================================
:: 1. Date         : 18/12/2026 (B.E. 2569 / A.D. 2026)
:: 2. File Name    : Upload to Github.bat
:: 3. Version      : 1.1
:: 4. Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
:: 5. File Location: Upload to Github.bat
:: 6. Description  : Build, test, and push Thai OpenUtau to GitHub Main using dynamic version.txt with strict error gates and logging.
:: ============================================================================

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"
cd /d "%ROOT_DIR%"

set "LOG_DIR=%ROOT_DIR%\Logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"
set "LOG_FILE=%LOG_DIR%\Upload_to_Github.log"

echo ============================================================================ >> "%LOG_FILE%"
echo [INFO] Upload to Github started at %DATE% %TIME% >> "%LOG_FILE%"

set "APP_VER=4.0.0"
if exist "%ROOT_DIR%\version.txt" (
    for /f "usebackq tokens=1,2 delims==" %%A in ("%ROOT_DIR%\version.txt") do (
        if /i "%%A"=="Version" set "APP_VER=%%B"
    )
)

echo [INFO] Target Release Version: v%APP_VER%
echo [INFO] Target Release Version: v%APP_VER% >> "%LOG_FILE%"

echo [STEP 1/4] Building Thai OpenUtau.sln (Release)...
:: ============================================================================
:: Set globalization invariant for .NET build/test operations
:: Must be set before build/test to ensure consistent culture handling
:: ============================================================================
set "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1"
dotnet build "Thai OpenUtau.sln" -c Release --no-incremental >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [ERROR] Build failed! Aborting GitHub push. See log: %LOG_FILE%
    echo [ERROR] Build failed with exit code %ERRORLEVEL% >> "%LOG_FILE%"
    exit /b 1
)

echo [STEP 2/4] Running OpenUtau.Test (Release)...
:: Reset globalization invariant for test operations
set "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0"
dotnet test --project "OpenUtau.Test\OpenUtau.Test.csproj" -c Release --no-build >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [ERROR] Unit tests failed! Aborting GitHub push. See log: %LOG_FILE%
    echo [ERROR] Unit tests failed with exit code %ERRORLEVEL% >> "%LOG_FILE%"
    exit /b 1
)

echo [STEP 3/4] Staging and committing changes for v%APP_VER%...
git add -A >> "%LOG_FILE%" 2>&1
git diff --cached --quiet
if errorlevel 1 (
    git commit -m "Release Thai OpenUtau v%APP_VER%: Zero-Defect Audit, Bug Fixes & Packaging" >> "%LOG_FILE%" 2>&1
    if errorlevel 1 (
        echo [ERROR] git commit failed! See log: %LOG_FILE%
        exit /b 1
    )
) else (
    echo [INFO] No new staged changes to commit.
    echo [INFO] No new staged changes to commit. >> "%LOG_FILE%"
)

echo [STEP 4/4] Pushing to origin Main...
git push origin Main >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [ERROR] git push failed! See log: %LOG_FILE%
    exit /b 1
)

echo [SUCCESS] Thai OpenUtau v%APP_VER% built, tested, and pushed to origin Main!
echo [SUCCESS] Completed successfully at %DATE% %TIME% >> "%LOG_FILE%"
exit /b 0
