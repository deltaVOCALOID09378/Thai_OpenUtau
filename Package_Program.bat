@echo off
rem ======================================================================
rem Date         : 23/12/2026 (B.E. 2569 / A.D. 2026)
rem File Name    : Package_Program.bat
rem Version      : 3.0
rem Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by DELTA SYNTH ]
rem Location     : Package_Program.bat (root)
rem Description  : Delegates to Tools\Package_Program.bat (canonical packaging script per My_Mapping.md).
rem                v3.0: Root wrapper that delegates to Tools\Package_Program.bat to avoid code duplication.
rem ======================================================================

setlocal enabledelayedexpansion
title DELTA SYNTH - Thai OpenUtau Packaging Pipeline v3.0 (Root Wrapper)
color 0B
chcp 65001 >nul

echo [INFO] Delegating to canonical packaging script: Tools\Package_Program.bat
echo.

if exist "Tools\Package_Program.bat" (
    call "Tools\Package_Program.bat" %*
    exit /b %errorlevel%
) else (
    color 0C
    echo [ERROR] Canonical packaging script not found: Tools\Package_Program.bat
    echo Please ensure Tools\Package_Program.bat exists before running this wrapper.
    echo.
    pause
    exit /b 1
)