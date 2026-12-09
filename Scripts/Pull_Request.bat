@echo off
setlocal enabledelayedexpansion
:: ==============================================================================
:: Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
:: File Name    : Pull_Request.bat
:: Version      : 1.2
:: Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
:: File Location: Scripts/Pull_Request.bat
:: Description  : Consolidated Git branch sync and PR head fetch utility (merged Pull_Request.bat + Pull_Request-1.bat) with Drag & Drop repo path and logging.
:: ==============================================================================
chcp 65001 >nul

set "REPO_DIR=%~dp0.."
if not "%~1"=="" (
    if exist "%~1\.git" set "REPO_DIR=%~1"
)

pushd "%REPO_DIR%" || exit /b 1

set "LOG_DIR=%CD%\Published\Release_Logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" >nul 2>&1
set "LOG_FILE=%LOG_DIR%\Git_Pull_Request_Sync.log"

echo [%DATE% %TIME%] Starting Pull_Request.bat v1.2 in %CD% >> "%LOG_FILE%"

if /i "%~1"=="/PR" goto :FETCH_PRS
if /i "%~2"=="/PR" goto :FETCH_PRS

echo [INFO] Synchronizing Main branch and preparing unified release branch...
git checkout Main >> "%LOG_FILE%" 2>&1 || git checkout main >> "%LOG_FILE%" 2>&1
git pull origin Main >> "%LOG_FILE%" 2>&1 || git pull origin main >> "%LOG_FILE%" 2>&1
git checkout -B consolidate/unified-release >> "%LOG_FILE%" 2>&1
if errorlevel 1 (
    echo [ERROR] Git branch synchronization failed. Check %LOG_FILE% for details.
    popd
    if not defined NO_PROMPT pause
    exit /b 1
)
echo [SUCCESS] Synchronized Main and switched to consolidate/unified-release.
popd
if not defined NO_PROMPT pause
exit /b 0

:FETCH_PRS
echo [INFO] Fetching historical Pull Request heads (PR #10, #11, #13, #14, #16, #17)...
for %%P in (10 11 13 14 16 17) do (
    echo   Fetching pull/%%P/head:pr-%%P ...
    git fetch origin pull/%%P/head:pr-%%P >> "%LOG_FILE%" 2>&1
)
echo [SUCCESS] Completed PR fetch sequence. Log saved to %LOG_FILE%.
popd
if not defined NO_PROMPT pause
exit /b 0
