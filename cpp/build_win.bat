@echo off
setlocal enabledelayedexpansion
:: ==============================================================================
:: Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
:: File Name    : build_win.bat
:: Version      : 1.4
:: Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau / Worldline Project ]
:: File Location: cpp/build_win.bat
:: Description  : Consolidated Bazel multi-architecture builder for worldline.dll with local bazel.exe fallback, Drag & Drop target support, and release logging.
:: ==============================================================================
title DELTA SYNTH - Worldline Bazel Builder
color 0B
chcp 65001 >nul

pushd "%~dp0"

set "LOG_DIR=%~dp0..\Published\Release_Logs"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" >nul 2>&1
set "LOG_FILE=%LOG_DIR%\Worldline_Build.log"
echo [%DATE% %TIME%] Starting build_win.bat v1.4 > "%LOG_FILE%"

echo ========================================================
echo      WORLDLINE MULTI-ARCHITECTURE BUILDER (v1.4)
echo      Made And Checked By DELTA SYNTH
echo ========================================================
echo.

set "BAZEL_BIN=bazel"
where bazel >nul 2>&1
if errorlevel 1 (
    if exist "%~dp0bazel.exe" (
        set "BAZEL_BIN=%~dp0bazel.exe"
        echo [INFO] Using local Bazel executable: !BAZEL_BIN!
    ) else (
        echo [ERROR] 'bazel' not found in PATH or cpp\bazel.exe. Please install Bazel/Bazelisk first.
        echo [%DATE% %TIME%] [ERROR] Bazel executable missing. >> "%LOG_FILE%"
        goto :FAIL
    )
)

goto :MAIN

:BUILD
echo [INFO] ========================================================
echo [INFO] Starting build for Architecture: %~1 (CPU: %~2)
echo [INFO] ========================================================
echo [%DATE% %TIME%] Building %~1 (%~2)... >> "%LOG_FILE%"

if not exist "..\runtimes\%~1\native" (
    echo [INFO] Creating directory: ..\runtimes\%~1\native
    mkdir "..\runtimes\%~1\native"
    if errorlevel 1 (
        echo [ERROR] Failed to create directory: ..\runtimes\%~1\native
        exit /b 1
    )
)

echo [INFO] Executing Bazel build command...
"%BAZEL_BIN%" build //worldline:worldline -c opt --cpu=%~2
if errorlevel 1 (
    echo [ERROR] Bazel build failed for %~1!
    echo [%DATE% %TIME%] [ERROR] Bazel build failed for %~1. >> "%LOG_FILE%"
    exit /b 1
)

if exist "bazel-bin\worldline\worldline.dll" (
    echo [INFO] Removing read-only attribute...
    attrib -r "bazel-bin\worldline\worldline.dll"

    echo [INFO] Copying DLL to target directory...
    copy /Y "bazel-bin\worldline\worldline.dll" "..\runtimes\%~1\native\"
    if errorlevel 1 (
        echo [ERROR] Failed to copy DLL! Close OpenUtau if worldline.dll is in use.
        exit /b 1
    )

    echo [SUCCESS] Build and copy completed for %~1.
    echo [%DATE% %TIME%] [SUCCESS] Built and copied %~1. >> "%LOG_FILE%"
) else (
    echo [ERROR] Output file 'bazel-bin\worldline\worldline.dll' not found!
    exit /b 1
)
echo.
exit /b 0

:MAIN
echo [INFO] Working Directory: %CD%
echo [INFO] Initiating build sequence...
echo.

if /i "%~1"=="win-x64" (
    call :BUILD win-x64 x64_windows
    if errorlevel 1 goto :FAIL
    goto :DONE
)

:: Build for win-x64
call :BUILD win-x64 x64_windows
if errorlevel 1 goto :FAIL

:: Build for win-x86
call :BUILD win-x86 x64_x86_windows
if errorlevel 1 goto :FAIL

:: Build for win-arm64 (Requires VS ARM64 C++ Build Tools)
call :BUILD win-arm64 arm64_windows
if errorlevel 1 goto :FAIL

:DONE
echo ========================================================
echo [SUCCESS] ALL BUILDS COMPLETED SUCCESSFULLY.
echo ========================================================
popd
if not defined NO_PROMPT pause
exit /b 0

:FAIL
echo ========================================================
echo [CRITICAL ERROR] BUILD SEQUENCE HALTED DUE TO ERRORS.
echo ========================================================
popd
if not defined NO_PROMPT pause
exit /b 1
