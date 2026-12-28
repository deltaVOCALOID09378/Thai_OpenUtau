@echo off
chcp 65001 >nul 2>&1
setlocal EnableExtensions EnableDelayedExpansion
:: ============================================================================
:: File Name   : Sync_OpenCode_Ecosystem.bat
:: Version     : 1.0
:: Target Path : Tools\Sync_OpenCode_Ecosystem.bat
:: Purpose     : Verify cross-platform CLI tools (GitHub, Google Cloud,
::               Cloudflare, Claude, Codex, VS Code, Ollama, OpenCode) and
::               sync shared AGENTS.md instructions across all AI harnesses.
:: Credits     : Made And Checked By DELTA SYNTH & Gemini AI
::               Original by DELTA SYNTH
:: ============================================================================

set "SCRIPT_DIR=%~dp0"
set "PROJECT_ROOT=%CD%"
set "LOG_DIR=%SCRIPT_DIR%logs"
set "LOG_FILE=%LOG_DIR%\Sync_OpenCode_Ecosystem.log"
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" >nul 2>&1

echo ============================================================================
echo  DELTA SYNTH - OpenCode Multi-Platform Ecosystem Sync & Health Check (v1.0)
echo ============================================================================
echo [%DATE% %TIME%] [START] Workspace: "%PROJECT_ROOT%">> "%LOG_FILE%"

:: 1. Ensure Global OpenCode Config Directory Exists
set "OPENCODE_DIR=%USERPROFILE%\.config\opencode"
if not exist "%OPENCODE_DIR%" (
    mkdir "%OPENCODE_DIR%" >nul 2>&1
    echo [INFO] Created OpenCode global config folder: "%OPENCODE_DIR%"
    echo [%DATE% %TIME%] [INFO] Created "%OPENCODE_DIR%">> "%LOG_FILE%"
)

:: 2. Check Installed Cross-Platform CLI Tools
echo.
echo [Step 1/2] Checking connected CLI tools on PATH...
for %%T in (opencode node npx code gh gcloud wrangler claude codex ollama) do (
    where %%T >nul 2>&1
    if !errorlevel! equ 0 (
        echo   [OK]      %%T
        echo [%DATE% %TIME%] [OK] Tool found: %%T>> "%LOG_FILE%"
    ) else (
        echo   [MISSING] %%T  ^(optional - install if needed^)
        echo [%DATE% %TIME%] [WARN] Tool missing: %%T>> "%LOG_FILE%"
    )
)

:: 3. Link Shared AGENTS.md to Claude, Gemini, and Copilot (Preserve existing)
echo.
echo [Step 2/2] Syncing AGENTS.md across Claude, Gemini, and Copilot...
if exist "%PROJECT_ROOT%\AGENTS.md" (
    if not exist "%PROJECT_ROOT%\CLAUDE.md" (
        mklink /H "%PROJECT_ROOT%\CLAUDE.md" "%PROJECT_ROOT%\AGENTS.md" >nul 2>&1
        if !errorlevel! equ 0 (
            echo   [LINKED]  CLAUDE.md ^<-^> AGENTS.md
            echo [%DATE% %TIME%] [INFO] Hardlinked CLAUDE.md to AGENTS.md>> "%LOG_FILE%"
        )
    ) else (
        echo   [SKIP]    CLAUDE.md already exists ^(preserved^)
    )

    if not exist "%PROJECT_ROOT%\GEMINI.md" (
        mklink /H "%PROJECT_ROOT%\GEMINI.md" "%PROJECT_ROOT%\AGENTS.md" >nul 2>&1
        if !errorlevel! equ 0 (
            echo   [LINKED]  GEMINI.md ^<-^> AGENTS.md
            echo [%DATE% %TIME%] [INFO] Hardlinked GEMINI.md to AGENTS.md>> "%LOG_FILE%"
        )
    ) else (
        echo   [SKIP]    GEMINI.md already exists ^(preserved^)
    )

    if not exist "%PROJECT_ROOT%\.github" mkdir "%PROJECT_ROOT%\.github" >nul 2>&1
    if not exist "%PROJECT_ROOT%\.github\copilot-instructions.md" (
        mklink /H "%PROJECT_ROOT%\.github\copilot-instructions.md" "%PROJECT_ROOT%\AGENTS.md" >nul 2>&1
        if !errorlevel! equ 0 (
            echo   [LINKED]  .github\copilot-instructions.md ^<-^> AGENTS.md
            echo [%DATE% %TIME%] [INFO] Hardlinked copilot-instructions.md to AGENTS.md>> "%LOG_FILE%"
        )
    ) else (
        echo   [SKIP]    .github\copilot-instructions.md already exists ^(preserved^)
    )
) else (
    echo   [WARN]    AGENTS.md not found in "%PROJECT_ROOT%". Skipping link step.
    echo [%DATE% %TIME%] [WARN] AGENTS.md not found in workspace>> "%LOG_FILE%"
)

echo.
echo [DONE] Health check and sync complete. Log saved to:
echo        "%LOG_FILE%"
echo [%DATE% %TIME%] [END] Completed successfully.>> "%LOG_FILE%"
endlocal & exit /b 0