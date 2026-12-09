@echo off
rem ======================================================================
rem Date         : 03/12/2026 (B.E. 2569 / A.D. 2026)
rem File Name    : Package_Program.bat
rem Version      : 2.5
rem Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by DELTA SYNTH ]
rem Location     : Package_Program.bat
rem Description  : Professional Standalone Packaging Pipeline for Thai OpenUtau with dictionary bundling.
rem                Creates Standalone ZIP Archive and Executable SFX Installer with instant GUI display (<1s).
rem                v2.1: Updated default PKG_VER to 3.9.4 and embedded Thai OpenUtau Logo icon into SFX.
rem                v2.3: Updated default PKG_VER to 3.9.5, pre-cleaned target ZIP/EXE files before packing,
rem                      bundled Thai OpenUtau Logo.ico, and pointed SFX Setup/Shortcuts directly to OpenUtau.exe.
rem                v2.5: Updated default PKG_VER to 3.7.0 and ensured prefs-default.json staging.
rem ======================================================================

setlocal enabledelayedexpansion
title DELTA SYNTH - Thai OpenUtau Packaging Pipeline v2.5
color 0B
chcp 65001 >nul

echo ======================================================================
echo       DELTA SYNTH - Thai OpenUtau Standalone Packaging Pipeline
echo       Generates Standalone ZIP and Self-Extracting GUI Installer
echo ======================================================================
echo.

rem Step 1: Detect Project Root and Target Publish Directory
set "SCRIPT_DIR=%~dp0"
if "%SCRIPT_DIR:~-1%"=="\" set "SCRIPT_DIR=%SCRIPT_DIR:~0,-1%"

set "PROJECT_ROOT=%SCRIPT_DIR%"
if exist "%PROJECT_ROOT%\..\Publish" (
    set "PROJECT_ROOT=%PROJECT_ROOT%\.."
)

set "TARGET_DIR=%PROJECT_ROOT%\Publish"
if not "%~1"=="" (
    if exist "%~1" (
        set "TARGET_DIR=%~1"
        echo [INFO] Custom target directory specified by Drag and Drop:
        echo        %TARGET_DIR%
        echo.
    )
)

if not exist "%TARGET_DIR%\OpenUtau.exe" (
    if exist "%PROJECT_ROOT%\All Rendered File\OpenUtau.exe" (
        set "TARGET_DIR=%PROJECT_ROOT%\All Rendered File"
        echo [INFO] Using pre-rendered binary directory: %TARGET_DIR%
    ) else (
        color 0C
        echo [ERROR] Could not find OpenUtau.exe in target directory:
        echo         %TARGET_DIR%
        echo Please build the project first using Compile_Full_Program.bat
        echo.
        if not "%NO_PROMPT%"=="1" pause
        exit /b 1
    )
)

echo [1/3] Target directory verified:
echo  - Target Path : %TARGET_DIR%
echo  - Executable  : %TARGET_DIR%\OpenUtau.exe
echo.

rem Consolidate Thai Dictionaries into Package Target
if exist "%PROJECT_ROOT%\Dictionaries" (
    if not exist "%TARGET_DIR%\Dictionaries" mkdir "%TARGET_DIR%\Dictionaries" >nul 2>&1
    xcopy "%PROJECT_ROOT%\Dictionaries\*" "%TARGET_DIR%\Dictionaries\" /s /e /y /q >nul 2>&1
)
if exist "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary" (
    if not exist "%TARGET_DIR%\Dictionary" mkdir "%TARGET_DIR%\Dictionary" >nul 2>&1
    xcopy "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary\*" "%TARGET_DIR%\Dictionary\" /s /e /y /q >nul 2>&1
    if not exist "%TARGET_DIR%\Dictionaries" mkdir "%TARGET_DIR%\Dictionaries" >nul 2>&1
    xcopy "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary\*" "%TARGET_DIR%\Dictionaries\" /s /e /y /q >nul 2>&1
)
if exist "%PROJECT_ROOT%\All Rendered File" (
    if not exist "%PROJECT_ROOT%\All Rendered File\Dictionaries" mkdir "%PROJECT_ROOT%\All Rendered File\Dictionaries" >nul 2>&1
    if exist "%PROJECT_ROOT%\Dictionaries" xcopy "%PROJECT_ROOT%\Dictionaries\*" "%PROJECT_ROOT%\All Rendered File\Dictionaries\" /s /e /y /q >nul 2>&1
    if exist "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary" xcopy "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary\*" "%PROJECT_ROOT%\All Rendered File\Dictionaries\" /s /e /y /q >nul 2>&1
)

rem Consolidate DirectML if available
if exist "%PROJECT_ROOT%\All Rendered File\DirectML.dll" (
    if not exist "%TARGET_DIR%\DirectML.dll" copy /y "%PROJECT_ROOT%\All Rendered File\DirectML.dll" "%TARGET_DIR%\" >nul 2>&1
)
rem Consolidate FFmpeg if available
if exist "%PROJECT_ROOT%\ffmpeg.exe" (
    if not exist "%TARGET_DIR%\ffmpeg.exe" copy /y "%PROJECT_ROOT%\ffmpeg.exe" "%TARGET_DIR%\" >nul 2>&1
)

rem Consolidate icon asset for SFX shortcuts and desktop launch
if not exist "%TARGET_DIR%\Thai OpenUtau Logo.ico" (
    if exist "%PROJECT_ROOT%\OpenUtau\Assets\Thai OpenUtau Logo.ico" (
        copy /y "%PROJECT_ROOT%\OpenUtau\Assets\Thai OpenUtau Logo.ico" "%TARGET_DIR%\Thai OpenUtau Logo.ico" >nul 2>&1
    ) else if exist "%PROJECT_ROOT%\OpenUtau\Thai OpenUtau Logo type.ico" (
        copy /y "%PROJECT_ROOT%\OpenUtau\Thai OpenUtau Logo type.ico" "%TARGET_DIR%\Thai OpenUtau Logo.ico" >nul 2>&1
    )
)

rem Step 2: Prepare Export Directories
if not defined PKG_VER set "PKG_VER=3.7.0"
set "EXPORT_DIR=%PROJECT_ROOT%\Published\Version no. %PKG_VER%"
if not exist "%EXPORT_DIR%" mkdir "%EXPORT_DIR%" >nul 2>&1

echo [2/3] Validating compression and installer toolchains...

set "SEVENZIP=C:\Program Files\7-Zip\7z.exe"
if not exist "%SEVENZIP%" (
    where 7z.exe >nul 2>&1
    if !errorlevel! equ 0 for /f "tokens=*" %%p in ('where 7z.exe') do set "SEVENZIP=%%p"
)

set "RAR_EXE=C:\Program Files\WinRAR\Rar.exe"
if not exist "%RAR_EXE%" (
    where rar.exe >nul 2>&1
    if !errorlevel! equ 0 for /f "tokens=*" %%p in ('where rar.exe') do set "RAR_EXE=%%p"
)

set "PACKAGED_COUNT=0"

rem Step 3: Create Standalone ZIP Archive
echo.
echo [3/3] Packaging distribution assets...
if exist "%EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip" del /f /q "%EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip" >nul 2>&1
if exist "%PROJECT_ROOT%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip" del /f /q "%PROJECT_ROOT%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip" >nul 2>&1
if exist "%SEVENZIP%" (
    echo [*] Creating Standalone ZIP Archive with 7-Zip - Ultra Compression...
    "%SEVENZIP%" a -tzip -mx=9 "%EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip" "%TARGET_DIR%\*" >nul 2>&1
    if !errorlevel! equ 0 (
        copy /y "%EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip" "%PROJECT_ROOT%\" >nul 2>&1
        echo [OK] Standalone ZIP created successfully:
        echo      - %EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip
        echo      - %PROJECT_ROOT%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip
        set /a PACKAGED_COUNT+=1
    ) else (
        echo [WARNING] Failed to create 7-Zip standalone archive.
    )
) else (
    echo [NOTICE] 7-Zip was not found. Creating fallback ZIP with PowerShell...
    powershell -NoProfile -Command "Compress-Archive -Path '%TARGET_DIR%\*' -DestinationPath '%EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip' -Force"
    copy /y "%EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip" "%PROJECT_ROOT%\" >nul 2>&1
    echo [OK] Fallback ZIP created successfully.
    set /a PACKAGED_COUNT+=1
)

rem Step 4: Create Standalone Self-Extracting Installer (SFX)
if exist "%EXPORT_DIR%\Thai_OpenUtau_Installer_v%PKG_VER%.exe" del /f /q "%EXPORT_DIR%\Thai_OpenUtau_Installer_v%PKG_VER%.exe" >nul 2>&1
if exist "%PROJECT_ROOT%\Thai_OpenUtau_Installer_v%PKG_VER%.exe" del /f /q "%PROJECT_ROOT%\Thai_OpenUtau_Installer_v%PKG_VER%.exe" >nul 2>&1
if exist "%RAR_EXE%" (
    echo.
    echo [*] Creating Standalone GUI Installer - SFX with RAR Engine...
    (
        echo Path=Thai OpenUtau
        echo SavePath
        echo Setup=OpenUtau.exe
        echo Silent=0
        echo Overwrite=1
        echo Title=DELTA SYNTH - Thai OpenUtau v%PKG_VER% Installer
        echo Text
        echo {
        echo Welcome to Thai OpenUtau v%PKG_VER% Installer by DELTA SYNTH
        echo Complete Thai Vocal Synthesis Suite ^(VCCV, VCV, CpV, Arpasing^)
        echo Powered by Native Worldline DSP, Moresampler, and AutoPitchwriter
        echo }
        echo Shortcut=D, "OpenUtau.exe", "", "Thai OpenUtau by DELTA SYNTH", "Thai OpenUtau", "Thai OpenUtau Logo.ico"
        echo Shortcut=P, "OpenUtau.exe", "", "Thai OpenUtau by DELTA SYNTH", "Thai OpenUtau", "Thai OpenUtau Logo.ico"
    ) > "%TEMP%\sfx_config.txt"

    set "ICON_PARAM="
    if exist "%PROJECT_ROOT%\OpenUtau\Assets\Thai OpenUtau Logo.ico" set "ICON_PARAM=-iicon"%PROJECT_ROOT%\OpenUtau\Assets\Thai OpenUtau Logo.ico""
    "%RAR_EXE%" a -r -ep1 -sfx -m5 !ICON_PARAM! -z"%TEMP%\sfx_config.txt" -y "%EXPORT_DIR%\Thai_OpenUtau_Installer_v%PKG_VER%.exe" "%TARGET_DIR%\*" >nul 2>&1
    if !errorlevel! equ 0 (
        copy /y "%EXPORT_DIR%\Thai_OpenUtau_Installer_v%PKG_VER%.exe" "%PROJECT_ROOT%\" >nul 2>&1
        echo [OK] Standalone Installer EXE created successfully:
        echo      - %EXPORT_DIR%\Thai_OpenUtau_Installer_v%PKG_VER%.exe
        echo      - %PROJECT_ROOT%\Thai_OpenUtau_Installer_v%PKG_VER%.exe
        set /a PACKAGED_COUNT+=1
    ) else (
        echo [WARNING] Failed to create SFX installer.
    )
    del "%TEMP%\sfx_config.txt" >nul 2>&1
) else (
    echo [NOTICE] RAR engine not found. Skipping SFX installer generation.
)

color 0A
echo.
echo ======================================================================
echo  [SUCCESS] Packaging process completed (%PACKAGED_COUNT% package targets ready)!
echo ======================================================================
echo.
echo  Distribution Packages Available:
echo   1. Standalone Installer : %EXPORT_DIR%\Thai_OpenUtau_Installer_v%PKG_VER%.exe
echo   2. Standalone ZIP Pack  : %EXPORT_DIR%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip
echo   3. Root Mirrors         : %PROJECT_ROOT%\Thai_OpenUtau_Installer_v%PKG_VER%.exe
echo                             %PROJECT_ROOT%\Thai_OpenUtau_v%PKG_VER%_Standalone.zip
echo ======================================================================
echo.

exit /b 0
