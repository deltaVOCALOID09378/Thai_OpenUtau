@echo off
rem ======================================================================
rem Date         : 03/12/2026 (B.E. 2569 / A.D. 2026)
rem File Name    : Compile_Full_Program.bat
rem Version      : 4.0 (Full Standalone Release Builder + Auto DLL Pack Sync)
rem Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by DELTA SYNTH ]
rem File Location: Root Directory of the Project (D:\Program Developing\Thai_OpenUtau\)
rem Description  : Professional full-stack compilation and publishing pipeline for Thai OpenUtau.
rem                Builds OpenUtau in Release mode and produces a fully consolidated,
rem                ready-to-run application in the "Publish" folder.
rem                v3.5.0: env switches SKIP_BUMP=1 and NO_PROMPT=1 added for Release_Cycle.bat.
rem                v3.7.0: Cleans stale runtime binaries/configs in Publish before publishing and
rem                verifies self-contained hostfxr/includedFrameworks integrity after publish.
rem ======================================================================

setlocal enabledelayedexpansion
title DELTA SYNTH - Thai OpenUtau Full Program Compiler v4.0.1
color 0B
chcp 65001 >nul
set "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1"

echo ======================================================================
echo       DELTA SYNTH - Thai OpenUtau Full Program Compiler v4.0.1
echo       Compiles the entire solution into a ready-to-run package
echo       Target Workspace: D:\Program Developing\Thai_OpenUtau\
echo ======================================================================
echo.

rem Step 1: Detect Project Directory Structure
set "PROJECT_ROOT=%~dp0"
if "%PROJECT_ROOT:~-1%"=="\" set "PROJECT_ROOT=%PROJECT_ROOT:~0,-1%"

if not "%~1"=="" (
    if exist "%~1" set "PROJECT_ROOT=%~1"
)

cd /d "%PROJECT_ROOT%" 2>nul

if exist "OpenUtau\OpenUtau.csproj" (
    set "TARGET_CSPROJ=OpenUtau\OpenUtau.csproj"
) else if exist "OpenUtau.csproj" (
    cd ..
    set "PROJECT_ROOT=%CD%"
    set "TARGET_CSPROJ=OpenUtau\OpenUtau.csproj"
) else if exist "Thai OpenUtau.sln" (
    set "TARGET_CSPROJ=OpenUtau\OpenUtau.csproj"
) else (
    color 0C
    echo [ERROR] Could not locate OpenUtau project or solution files.
    echo Please ensure this script is run from: D:\Program Developing\Thai_OpenUtau\
    echo Current Directory: %CD%
    echo.
    pause
    exit /b 1
)

echo [1/4] Project Environment Verified:
echo  - Project Root : %PROJECT_ROOT%
echo  - Target Csproj: %TARGET_CSPROJ%
echo.

rem Step 2: Validate .NET SDK Toolchain
echo [2/4] Verifying .NET SDK environment...
where dotnet >nul 2>&1
if !errorlevel! neq 0 (
    color 0C
    echo [ERROR] The "dotnet" CLI tool was not found in System PATH.
    echo Please install the .NET 10.0 SDK from: https://dotnet.microsoft.com/download/dotnet/10.0
    echo.
    pause
    exit /b 1
)

for /f "tokens=*" %%v in ('dotnet --version 2^>nul') do set "DOTNET_VER=%%v"
echo [*] .NET SDK Version detected: %DOTNET_VER%
echo [OK] Toolchain confirmed ready.
echo.

rem Step 2.5: Automated Version Bumping (DELTA SYNTH Formula)
if /i not "%SKIP_BUMP%"=="1" if exist "%PROJECT_ROOT%\BumpVersion.ps1" (
    echo [*] Executing DELTA SYNTH automated version bumper...
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PROJECT_ROOT%\BumpVersion.ps1"
    echo.
)

rem Step 3: Full Application Compilation and Publishing
set "DOTNET_ROLL_FORWARD=LatestMajor"
set "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1"
set "OUTPUT_DIR=%PROJECT_ROOT%\Publish"
echo [3/4] Compiling and publishing full program to Release mode...
echo [*] Output Destination: %OUTPUT_DIR%
echo.

if not exist "%OUTPUT_DIR%" mkdir "%OUTPUT_DIR%" >nul 2>&1

rem Clean stale root runtime binaries and configs before self-contained publish
del /f /q "%OUTPUT_DIR%\*.dll" "%OUTPUT_DIR%\*.exe" "%OUTPUT_DIR%\*.json" "%OUTPUT_DIR%\*.pdb" >nul 2>&1
if exist "%OUTPUT_DIR%\runtimes" rmdir /s /q "%OUTPUT_DIR%\runtimes" >nul 2>&1

rem Execute publish with runtime identifier for Windows x64
dotnet publish "%TARGET_CSPROJ%" -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -o "%OUTPUT_DIR%"

if !errorlevel! neq 0 (
    echo [*] Retrying publish with default target platform...
    dotnet publish "%TARGET_CSPROJ%" -c Release -r win-x64 --self-contained true -o "%OUTPUT_DIR%"
)

if !errorlevel! neq 0 (
    color 0C
    echo.
    echo [ERROR] Compilation failed with errors. Please review the build log above.
    pause
    exit /b 1
)

rem Ensure DirectML.dll redistributable (v1.15.4) is bundled next to OpenUtau.exe for DirectML AI rendering
if exist "%PROJECT_ROOT%\PrepareDirectML.ps1" (
    echo [*] Preparing DirectML.dll for DiffSinger GPU acceleration...
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PROJECT_ROOT%\PrepareDirectML.ps1" -Architecture x64 -Destination "%OUTPUT_DIR%"
    if not exist "%PROJECT_ROOT%\runtimes\win-x64\native\DirectML.dll" if exist "%OUTPUT_DIR%\DirectML.dll" (
        copy /y "%OUTPUT_DIR%\DirectML.dll" "%PROJECT_ROOT%\runtimes\win-x64\native\DirectML.dll" >nul 2>&1
    )
)

rem Verify self-contained runtime consistency (hostfxr.dll + includedFrameworks)
if not exist "%OUTPUT_DIR%\OpenUtau.dll" (
    color 0C
    echo [ERROR] Self-contained verification failed: missing OpenUtau.dll in Publish.
    pause
    exit /b 1
)
if not exist "%OUTPUT_DIR%\hostfxr.dll" (
    color 0C
    echo [ERROR] Self-contained verification failed: missing hostfxr.dll in Publish.
    pause
    exit /b 1
)
findstr /c:"includedFrameworks" "%OUTPUT_DIR%\OpenUtau.runtimeconfig.json" >nul 2>&1
if !errorlevel! neq 0 (
    color 0C
    echo [ERROR] Self-contained verification failed: OpenUtau.runtimeconfig.json lacks includedFrameworks.
    pause
    exit /b 1
)

echo.
echo [OK] Core compilation completed successfully.
echo.

rem Step 4: Asset Consolidation & Native Library Deployment
echo [4/4] Consolidating native libraries, plugins, and dependencies...

rem Consolidate Legacy Plugins (including Canon AutoPitchwriter)
if exist "%PROJECT_ROOT%\Plugins" (
    if not exist "%OUTPUT_DIR%\Plugins" mkdir "%OUTPUT_DIR%\Plugins" >nul 2>&1
    xcopy "%PROJECT_ROOT%\Plugins\*" "%OUTPUT_DIR%\Plugins\" /s /e /y /q >nul 2>&1
    echo [*] Plugins directory consolidated - Canon AutoPitchwriter ready.
)

rem Consolidate Builtin Plugin
if exist "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\bin\Release\net10.0\OpenUtau.Plugin.Builtin.dll" (
    copy /y "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\bin\Release\net10.0\OpenUtau.Plugin.Builtin.dll" "%OUTPUT_DIR%\" >nul 2>&1
    if not exist "%OUTPUT_DIR%\Plugins" mkdir "%OUTPUT_DIR%\Plugins" >nul 2>&1
    copy /y "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\bin\Release\net10.0\OpenUtau.Plugin.Builtin.dll" "%OUTPUT_DIR%\Plugins\" >nul 2>&1
    echo [*] OpenUtau.Plugin.Builtin.dll deployed.
)

rem Consolidate Worldline and SDL3 Native Libraries
if exist "%OUTPUT_DIR%\runtimes\win-x64\native\*.dll" (
    copy /y "%OUTPUT_DIR%\runtimes\win-x64\native\*.dll" "%OUTPUT_DIR%\" >nul 2>&1
    echo [*] Native runtime DLLs [win-x64] consolidated to root.
)
if exist "%PROJECT_ROOT%\worldline.dll" (
    copy /y "%PROJECT_ROOT%\worldline.dll" "%OUTPUT_DIR%\" >nul 2>&1
    echo [*] worldline.dll consolidated.
)
if exist "%PROJECT_ROOT%\All Rendered File\DirectML.dll" (
    copy /y "%PROJECT_ROOT%\All Rendered File\DirectML.dll" "%OUTPUT_DIR%\" >nul 2>&1
    echo [*] DirectML.dll consolidated.
)
if exist "%PROJECT_ROOT%\SDL3.dll" (
    copy /y "%PROJECT_ROOT%\SDL3.dll" "%OUTPUT_DIR%\" >nul 2>&1
    echo [*] SDL3.dll consolidated.
)
if exist "%PROJECT_ROOT%\ffmpeg.exe" (
    copy /y "%PROJECT_ROOT%\ffmpeg.exe" "%OUTPUT_DIR%\" >nul 2>&1
    echo [*] ffmpeg.exe consolidated.
)

rem Consolidate Wavtools and Resamplers if present
if exist "%PROJECT_ROOT%\Wavtools" (
    if not exist "%OUTPUT_DIR%\Wavtools" mkdir "%OUTPUT_DIR%\Wavtools" >nul 2>&1
    xcopy "%PROJECT_ROOT%\Wavtools\*" "%OUTPUT_DIR%\Wavtools\" /s /e /y /q >nul 2>&1
    echo [*] Wavtools directory consolidated.
)
if exist "%PROJECT_ROOT%\Resamplers" (
    if not exist "%OUTPUT_DIR%\Resamplers" mkdir "%OUTPUT_DIR%\Resamplers" >nul 2>&1
    xcopy "%PROJECT_ROOT%\Resamplers\*" "%OUTPUT_DIR%\Resamplers\" /s /e /y /q >nul 2>&1
    echo [*] Resamplers directory consolidated.
)

rem Consolidate Thai Dictionaries
if exist "%PROJECT_ROOT%\Dictionaries" (
    if not exist "%OUTPUT_DIR%\Dictionaries" mkdir "%OUTPUT_DIR%\Dictionaries" >nul 2>&1
    xcopy "%PROJECT_ROOT%\Dictionaries\*" "%OUTPUT_DIR%\Dictionaries\" /s /e /y /q >nul 2>&1
    echo [*] Dictionaries consolidated to Publish.
)
if exist "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary" (
    if not exist "%OUTPUT_DIR%\Dictionary" mkdir "%OUTPUT_DIR%\Dictionary" >nul 2>&1
    xcopy "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary\*" "%OUTPUT_DIR%\Dictionary\" /s /e /y /q >nul 2>&1
    if not exist "%OUTPUT_DIR%\Dictionaries" mkdir "%OUTPUT_DIR%\Dictionaries" >nul 2>&1
    xcopy "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary\*" "%OUTPUT_DIR%\Dictionaries\" /s /e /y /q >nul 2>&1
    echo [*] Builtin Dictionary consolidated to Publish.
)

rem Consolidate to All Rendered File if present
set "ALL_RENDERED=%PROJECT_ROOT%\All Rendered File"
if exist "%ALL_RENDERED%" (
    xcopy "%OUTPUT_DIR%\*" "%ALL_RENDERED%\" /s /e /y /q >nul 2>&1
    if not exist "%ALL_RENDERED%\Dictionaries" mkdir "%ALL_RENDERED%\Dictionaries" >nul 2>&1
    if exist "%PROJECT_ROOT%\Dictionaries" xcopy "%PROJECT_ROOT%\Dictionaries\*" "%ALL_RENDERED%\Dictionaries\" /s /e /y /q >nul 2>&1
    if exist "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary" xcopy "%PROJECT_ROOT%\OpenUtau.Plugin.Builtin\Dictionary\*" "%ALL_RENDERED%\Dictionaries\" /s /e /y /q >nul 2>&1
    if exist "%PROJECT_ROOT%\ffmpeg.exe" copy /y "%PROJECT_ROOT%\ffmpeg.exe" "%ALL_RENDERED%\" >nul 2>&1
    echo [*] Binaries and Dictionaries deployed to All Rendered File.
)

rem Step 4.5: Sync freshly compiled files to external DLL Pack directory (if present)
if not defined DLL_PACK_DIR set "DLL_PACK_DIR=E:\Program Files\Thai_OpenUtau_v4.0.2_DLL_Pack"
if exist "%DLL_PACK_DIR%" (
    echo [*] Syncing compiled binaries and assets to %DLL_PACK_DIR%...
    xcopy "%OUTPUT_DIR%\*" "%DLL_PACK_DIR%\" /s /e /y /q >nul 2>&1
    if !errorlevel! equ 0 (
        echo [OK] DLL Pack directory updated: %DLL_PACK_DIR%
    ) else (
        echo [WARN] Partial copy while updating DLL Pack directory: %DLL_PACK_DIR%
    )
)

rem Deploy Quick Launcher in Publish Folder
if exist "%PROJECT_ROOT%\Start-The-Program.bat" (
    copy /y "%PROJECT_ROOT%\Start-The-Program.bat" "%OUTPUT_DIR%\" >nul 2>&1
) else (
    (
        echo @echo off
        echo title DELTA SYNTH - Thai OpenUtau
        echo echo Starting Thai OpenUtau...
        echo start "" "OpenUtau.exe" %%*
        echo exit
    ) > "%OUTPUT_DIR%\Start-The-Program.bat"
)

color 0A
echo.
echo ======================================================================
echo  [SUCCESS] Thai OpenUtau compiled and published successfully!
echo ======================================================================
echo.
echo  Application Location:
echo   - Executable: %OUTPUT_DIR%\OpenUtau.exe
echo   - Launcher  : %OUTPUT_DIR%\Start-The-Program.bat
echo.
echo  The program is ready to run with all native libraries and plugins.
echo ======================================================================
echo.

if "%NO_PROMPT%"=="1" exit /b 0
set /p RUN_CHOICE="Do you want to launch Thai OpenUtau now? [Y/N]: "
if /i "%RUN_CHOICE%"=="Y" (
    echo Launching Thai OpenUtau...
    cd /d "%OUTPUT_DIR%"
    start "" "OpenUtau.exe"
)

exit /b 0
