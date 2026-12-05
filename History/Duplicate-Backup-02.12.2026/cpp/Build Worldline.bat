@echo off
setlocal enabledelayedexpansion
:: ==============================================================================
:: File Name: Build Worldline.bat
:: Version: 1.2
:: Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine
::         Original by Worldline Project
:: Description: Automated Bazel build script for multiple Windows architectures.
::              Hardened with pushd, tool check, and strict copy verification.
:: ==============================================================================
title DELTA SYNTH - Worldline Bazel Builder
color 0B
chcp 65001 >nul

pushd "%~dp0"

echo ========================================================
echo      WORLDLINE MULTI-ARCHITECTURE BUILDER
echo      Made And Checked By DELTA SYNTH
echo ========================================================
echo.

where bazel >nul 2>&1
if errorlevel 1 (
    echo [ERROR] 'bazel' not found in PATH. Please install Bazel/Bazelisk first.
    goto :FAIL
)

goto :MAIN

:BUILD
echo [INFO] ========================================================
echo [INFO] Starting build for Architecture: %~1 (CPU: %~2)
echo [INFO] ========================================================

if not exist "..\runtimes\%~1\native" (
    echo [INFO] Creating directory: ..\runtimes\%~1\native
    mkdir "..\runtimes\%~1\native"
    if errorlevel 1 (
        echo [ERROR] Failed to create directory: ..\runtimes\%~1\native
        exit /b 1
    )
)

echo [INFO] Executing Bazel build command...
bazel build //worldline:worldline -c opt --cpu=%~2
if errorlevel 1 (
    echo [ERROR] Bazel build failed for %~1!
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

:: Build for win-x64
call :BUILD win-x64 x64_windows
if errorlevel 1 goto :FAIL

:: Build for win-x86
call :BUILD win-x86 x64_x86_windows
if errorlevel 1 goto :FAIL

:: Build for win-arm64 (Requires VS ARM64 C++ Build Tools)
call :BUILD win-arm64 arm64_windows
if errorlevel 1 goto :FAIL

echo ========================================================
echo [SUCCESS] ALL BUILDS COMPLETED SUCCESSFULLY.
echo ========================================================
popd
pause
exit /b 0

:FAIL
echo ========================================================
echo [CRITICAL ERROR] BUILD SEQUENCE HALTED DUE TO ERRORS.
echo ========================================================
popd
pause
exit /b 1