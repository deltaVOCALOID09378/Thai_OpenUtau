@echo off
setlocal enabledelayedexpansion

:: ============================================================================
:: 1. Date         : 23/12/2026 (B.E. 2569 / A.D. 2026)
:: 2. File Name    : Verify-Build-And-Tests.bat
:: 3. Version      : 1.2
:: 4. Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
:: 5. File Location: Tools\Verify-Build-And-Tests.bat
:: 6. Description  : Zero-Defect verification gate running Release build (-warnaserror), OpenUtau.Test, and OpenUtau.UiTest with logging.
:: ============================================================================

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "ROOT_DIR=%%~fI"
cd /d "%ROOT_DIR%"

set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1"

set "LOG_DIR=%ROOT_DIR%\Logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"
set "LOG_FILE=%LOG_DIR%\Verify_Build_And_Tests.log"

echo ============================================================================ > "%LOG_FILE%"
echo [INFO] Verification Gate started at %DATE% %TIME% >> "%LOG_FILE%"
echo [INFO] Root Directory: %ROOT_DIR% >> "%LOG_FILE%"

echo ========================================================
echo   DELTA SYNTH - Thai OpenUtau Zero-Defect Verification
echo ========================================================

echo [STEP 1/3] Building Thai OpenUtau.sln (Release, -warnaserror)...
set "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1"
dotnet build "Thai OpenUtau.sln" -c Release -warnaserror --no-incremental >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [FAIL] Release build failed! Inspect log: %LOG_FILE%
    echo [FAIL] Release build failed with exit code !ERRORLEVEL! >> "%LOG_FILE%"
    exit /b 1
)
echo [PASS] Release build succeeded with 0 warnings and 0 errors.

echo [STEP 2/3] Running OpenUtau.Test (Release)...
set "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0"
dotnet test --project "OpenUtau.Test\OpenUtau.Test.csproj" -c Release --no-build >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [FAIL] OpenUtau.Test failed! Inspect log: %LOG_FILE%
    echo [FAIL] OpenUtau.Test failed with exit code !ERRORLEVEL! >> "%LOG_FILE%"
    exit /b 1
)
echo [PASS] OpenUtau.Test passed.

echo [STEP 3/3] Running OpenUtau.UiTest (Release)...
dotnet test --project "OpenUtau.UiTest\OpenUtau.UiTest.csproj" -c Release --no-build >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [FAIL] OpenUtau.UiTest failed! Inspect log: %LOG_FILE%
    echo [FAIL] OpenUtau.UiTest failed with exit code !ERRORLEVEL! >> "%LOG_FILE%"
    exit /b 1
)
echo [PASS] OpenUtau.UiTest passed.

echo.
echo [SUCCESS] All build and test gates passed cleanly!
echo [SUCCESS] Completed at %DATE% %TIME% >> "%LOG_FILE%"
exit /b 0
