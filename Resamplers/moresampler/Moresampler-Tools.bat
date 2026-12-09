@echo off
setlocal EnableExtensions EnableDelayedExpansion
title DELTA SYNTH - Moresampler Master Tool Coordinator
chcp 65001 >nul 2>&1
color 0B

:: ========================================================================
:: Date         : 29/11/2026 (B.E. 2569 / A.D. 2026)
:: File Name    : Moresampler-Tools.bat
:: Version      : 1.1
:: Author Credit: Made And Checked By DELTA SYNTH & All Agentic AI
::                Original by DELTA SYNTH
:: File Location: Resamplers/moresampler/Moresampler-Tools.bat
:: Description  : Interactive launcher and pipeline runner for Moresampler source tools.
::                Supports continuous Drag and Drop of voicebank directories,
::                safe path sanitization, local runtime detection, and session logging.
:: ========================================================================

set "SCRIPT_DIR=%~dp0"
if "!SCRIPT_DIR:~-1!"=="\" set "SCRIPT_DIR=!SCRIPT_DIR:~0,-1!"

set "TOOLS_DIR=!SCRIPT_DIR!\tools"
set "LOGS_DIR=!TOOLS_DIR!\logs"
set "COORDINATOR_SCRIPT=!TOOLS_DIR!\Program.moresampler_coordinator.py"

if not exist "!LOGS_DIR!" mkdir "!LOGS_DIR!" >nul 2>&1

set "STAMP="
for /f "usebackq delims=" %%t in (`powershell -NoProfile -Command "Get-Date -Format 'yyyyMMdd_HHmmss'" 2^>nul`) do set "STAMP=%%t"
if "!STAMP!"=="" set "STAMP=manual_session"
set "LOG_FILE=!LOGS_DIR!\session_!STAMP!.log"

>> "!LOG_FILE!" echo ========================================================================
>> "!LOG_FILE!" echo   Session Started: !STAMP!
>> "!LOG_FILE!" echo ========================================================================

:display_header
cls
echo ========================================================================
echo       DELTA SYNTH - Moresampler Master Tool Coordinator v1.1
echo       Primary Resampler Source Engine, Analyzers ^& Voicebank Suite
echo ========================================================================
echo.

set "PYTHON_EXE="
if exist "!SCRIPT_DIR!\runtime\python.exe" (
    set "PYTHON_EXE=!SCRIPT_DIR!\runtime\python.exe"
) else if exist "!SCRIPT_DIR!\..\runtime\python.exe" (
    set "PYTHON_EXE=!SCRIPT_DIR!\..\runtime\python.exe"
) else (
    for /f "usebackq delims=" %%p in (`where python 2^>nul`) do (
        if "!PYTHON_EXE!"=="" set "PYTHON_EXE=%%p"
    )
)

if "!PYTHON_EXE!"=="" (
    color 0C
    echo [ERROR] Python 3 runtime was not found in local runtime\python.exe or System PATH.
    echo [ERROR] Please install Python 3.10+ from https://www.python.org/
    >> "!LOG_FILE!" echo [ERROR] Python runtime not found
    pause
    exit /b 1
)

if not exist "!COORDINATOR_SCRIPT!" (
    color 0C
    echo [ERROR] Missing coordinator script: "!COORDINATOR_SCRIPT!"
    >> "!LOG_FILE!" echo [ERROR] Missing coordinator script: "!COORDINATOR_SCRIPT!"
    pause
    exit /b 1
)

set "TARGET_PATH=%~1"

if not "!TARGET_PATH!"=="" (
    goto sanitize_target
)

"!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" --interactive
set "EXIT_CODE=!ERRORLEVEL!"
>> "!LOG_FILE!" echo [INFO] Interactive session exited with code: !EXIT_CODE!
goto end_session

:sanitize_target
if "!TARGET_PATH:~-1!"=="\" set "TARGET_PATH=!TARGET_PATH:~0,-1!"

if not exist "!TARGET_PATH!" (
    color 0C
    echo [ERROR] Target path does not exist: "!TARGET_PATH!"
    >> "!LOG_FILE!" echo [ERROR] Target path does not exist: "!TARGET_PATH!"
    color 0B
    goto prompt_next_target
)

:target_menu
cls
echo ========================================================================
echo       DELTA SYNTH - Moresampler Master Tool Coordinator v1.1
echo       Primary Resampler Source Engine, Analyzers ^& Voicebank Suite
echo ========================================================================
echo.
echo [INFO] Active Voicebank Target: "!TARGET_PATH!"
>> "!LOG_FILE!" echo [INFO] Active Voicebank Target: "!TARGET_PATH!"
echo.
echo Select an action for this voicebank:
echo   [1] Run Full End-to-End Pipeline (Repair, Sync, Optimize, Tighten, Audit, Pack)
echo   [2] Optimize Thai Oto (VCCV / CVVC)
echo   [3] Balance VCV Multi-Pitch Oto
echo   [4] Balance Arpasing Oto
echo   [5] Repair WAV Extensions ^& Audio Headers
echo   [6] Audit Voicebank Integrity
echo   [7] Pack Voicebank to ZIP
echo   [8] Load Another Target Folder (Drag ^& Drop or Paste Path)
echo   [0] Exit Session
echo.

set "ACT_CHOICE="
set /p "ACT_CHOICE=Select an action (0-8): "

if "!ACT_CHOICE!"=="1" (
    >> "!LOG_FILE!" echo [RUN] pipeline-all on "!TARGET_PATH!"
    "!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" pipeline-all --path "!TARGET_PATH!"
    goto post_action
)
if "!ACT_CHOICE!"=="2" (
    >> "!LOG_FILE!" echo [RUN] optimize-thai on "!TARGET_PATH!"
    "!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" optimize-thai --path "!TARGET_PATH!"
    goto post_action
)
if "!ACT_CHOICE!"=="3" (
    >> "!LOG_FILE!" echo [RUN] balance-vcv on "!TARGET_PATH!"
    "!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" balance-vcv --path "!TARGET_PATH!"
    goto post_action
)
if "!ACT_CHOICE!"=="4" (
    >> "!LOG_FILE!" echo [RUN] balance-arpasing on "!TARGET_PATH!"
    "!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" balance-arpasing --path "!TARGET_PATH!"
    goto post_action
)
if "!ACT_CHOICE!"=="5" (
    >> "!LOG_FILE!" echo [RUN] repair-wav on "!TARGET_PATH!"
    "!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" repair-wav --path "!TARGET_PATH!"
    goto post_action
)
if "!ACT_CHOICE!"=="6" (
    >> "!LOG_FILE!" echo [RUN] audit on "!TARGET_PATH!"
    "!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" audit --path "!TARGET_PATH!"
    goto post_action
)
if "!ACT_CHOICE!"=="7" (
    >> "!LOG_FILE!" echo [RUN] pack on "!TARGET_PATH!"
    "!PYTHON_EXE!" "!COORDINATOR_SCRIPT!" pack --path "!TARGET_PATH!"
    goto post_action
)
if "!ACT_CHOICE!"=="8" (
    goto prompt_next_target
)
if "!ACT_CHOICE!"=="0" (
    goto end_session
)

echo.
echo [ERROR] Invalid selection. Please enter a number from 0 to 8.
timeout /t 2 >nul
goto target_menu

:post_action
set "LAST_EXIT=!ERRORLEVEL!"
>> "!LOG_FILE!" echo [STATUS] Command completed with exit code: !LAST_EXIT!
echo.
if "!LAST_EXIT!"=="0" (
    echo [OK] Action completed successfully.
) else (
    echo [WARN] Action finished with exit code: !LAST_EXIT!
)
echo.
pause
goto target_menu

:prompt_next_target
echo.
set "NEXT_INPUT="
set /p "NEXT_INPUT=Drag and drop a voicebank folder here (or press Enter to exit): "
if "!NEXT_INPUT!"=="" goto end_session
set "NEXT_INPUT=!NEXT_INPUT:"=!"
set "TARGET_PATH=!NEXT_INPUT!"
goto sanitize_target

:end_session
echo.
echo ========================================================================
echo [INFO] Session logged to: "!LOG_FILE!"
echo ========================================================================
echo.
pause
exit /b 0