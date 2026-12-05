@echo off
setlocal EnableExtensions
chcp 65001 >nul
title DELTA SYNTH - Smart Project Sync (In-Place Zero-Clutter)

REM ==============================================================================
REM 1. Date        : 04/12/2569 BE (04 December 2026 CE)
REM 2. File Name   : Smart_Project_Sync.bat
REM 3. Version     : v1.1
REM 4. Target Path : %~dp0Smart_Project_Sync.bat
REM 5. Credit      : Made And Checked By DELTA SYNTH & Gemini AI
REM                  Original by DELTA SYNTH
REM 6. Purpose     : Smart Drive-to-Project in-place sync with SHA-256 verification,
REM                  runtime protection, iterative scan, and persistent logging.
REM ==============================================================================

set "SYNC_BAT=%~f0"
set "SYNC_DEST=%~dp0"
set "SYNC_SELF=%~nx0"
set "SYNC_SRC=%~1"

REM Launch embedded PowerShell payload located after the start marker
powershell -NoProfile -ExecutionPolicy Bypass -Command "$c=[IO.File]::ReadAllText($env:SYNC_BAT,[Text.Encoding]::UTF8); $m='#__PS'+'_START__'; $p=$c.IndexOf($m); if($p -lt 0){ [Console]::Error.WriteLine('[ERROR] PowerShell payload marker not found.'); exit 1 }; Invoke-Expression $c.Substring($p+$m.Length)"
set "EXIT_CODE=%ERRORLEVEL%"

echo.
pause
exit /b %EXIT_CODE%

#__PS_START__
$ErrorActionPreference = 'Stop'

$stopwatch = [Diagnostics.Stopwatch]::StartNew()
$startTime = Get-Date
$utf8NoBom = New-Object System.Text.UTF8Encoding $false

# Preserve drive root trailing backslash (e.g. D:\) while trimming normal folder paths
$dest = $env:SYNC_DEST
if ($dest.Length -gt 3) {
    $dest = $dest.TrimEnd('\')
}
$self = $env:SYNC_SELF
$cfg  = Join-Path $dest '.sync_source_path'
$src  = $env:SYNC_SRC

# Initialize persistent log file (never deleted automatically)
$logDir  = Join-Path $dest 'logs'
$logFile = Join-Path $logDir 'Smart_Project_Sync.log'
if (-not (Test-Path -LiteralPath $logDir -PathType Container)) {
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null
}

function Write-SyncLog {
    param([string]$Message)
    $ts = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    [IO.File]::AppendAllText($logFile, "[$ts] $Message`r`n", $utf8NoBom)
}

Write-Host '======================================================================' -ForegroundColor White
Write-Host '  DELTA SYNTH - Smart Drive-to-Project Sync (In-Place Zero-Clutter)' -ForegroundColor Cyan
Write-Host '======================================================================' -ForegroundColor White
Write-Host ('[*] Target Project Folder : ' + $dest) -ForegroundColor Gray
Write-Host ('[*] Persistent Log File   : ' + $logFile) -ForegroundColor Gray
Write-Host ''

Write-SyncLog '======================================================================'
Write-SyncLog ('[START] Smart Project Sync initiated | Target: ' + $dest)

# 1. Resolve Source Path (Argument -> Saved Config -> Auto-Detect Drive -> Prompt)
if (-not [string]::IsNullOrWhiteSpace($src)) {
    $src = $src.Trim('"', ' ')
} elseif (Test-Path -LiteralPath $cfg -PathType Leaf) {
    $src = ([IO.File]::ReadAllText($cfg, [Text.Encoding]::UTF8)).Trim('"', ' ', "`r", "`n")
}

if ([string]::IsNullOrWhiteSpace($src) -or -not (Test-Path -LiteralPath $src -PathType Container)) {
    $leaf = Split-Path -Leaf $dest
    $candidates = @(
        ('G:\My Drive\' + $leaf),
        (Join-Path $env:USERPROFILE ('Google Drive\' + $leaf))
    )
    if (Test-Path -LiteralPath 'G:\' -PathType Container) {
        foreach ($sub in (Get-ChildItem -LiteralPath 'G:\' -Directory -ErrorAction SilentlyContinue)) {
            $candidates += (Join-Path $sub.FullName $leaf)
        }
    }
    foreach ($c in $candidates) {
        if (Test-Path -LiteralPath $c -PathType Container) {
            $src = $c
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($src) -or -not (Test-Path -LiteralPath $src -PathType Container)) {
    Write-Host '[!] Source Drive folder was not found automatically.' -ForegroundColor Yellow
    $src = (Read-Host 'Enter source Drive folder path (e.g. G:\My Drive\Thai_OpenUtau)').Trim('"', ' ')
    if ([string]::IsNullOrWhiteSpace($src) -or -not (Test-Path -LiteralPath $src -PathType Container)) {
        Write-Host '[ERROR] Invalid or missing source folder. Operation canceled.' -ForegroundColor Red
        Write-SyncLog ('[ERROR] Invalid or missing source folder: ' + $src)
        exit 1
    }
    [IO.File]::WriteAllText($cfg, $src, $utf8NoBom)
    Write-Host '[OK] Source path saved to .sync_source_path for future runs.' -ForegroundColor Green
    Write-SyncLog ('[INFO] Saved source path to .sync_source_path: ' + $src)
}

$srcFull  = (Resolve-Path -LiteralPath $src).Path
if ($srcFull.Length -gt 3) { $srcFull = $srcFull.TrimEnd('\') }
$destFull = (Resolve-Path -LiteralPath $dest).Path
if ($destFull.Length -gt 3) { $destFull = $destFull.TrimEnd('\') }

$srcPrefix = if ($srcFull.EndsWith('\')) { $srcFull } else { $srcFull + '\' }

if ($srcFull.Equals($destFull, [StringComparison]::OrdinalIgnoreCase)) {
    Write-Host '[ERROR] Source and destination folders cannot be the same.' -ForegroundColor Red
    Write-SyncLog '[ERROR] Source and destination folders are identical. Aborted.'
    exit 1
}

if ($destFull.StartsWith($srcPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    Write-Host '[ERROR] Destination folder cannot be inside the source folder.' -ForegroundColor Red
    Write-SyncLog '[ERROR] Destination folder is nested inside source folder. Aborted.'
    exit 1
}

Write-Host ('[1/4] Source (Drive) : ' + $srcFull) -ForegroundColor Cyan
Write-Host '[2/4] Scanning project files (skipping protected/build folders)...' -ForegroundColor Cyan
Write-SyncLog ('[INFO] Source resolved: ' + $srcFull)

# Exclude build artifacts, version control, persistent logs, and protected runtime directory
$excludeDirs = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
foreach ($d in @('.git', '.vs', 'bin', 'obj', 'Publish', 'AI_Agent_Commands_And_Archive', 'runtime', 'logs')) {
    [void]$excludeDirs.Add($d)
}

# Iterative directory traversal prevents descending into excluded folders on Google Drive
$srcFiles = New-Object 'System.Collections.Generic.List[System.IO.FileInfo]'
$dirStack = New-Object 'System.Collections.Generic.Stack[string]'
$dirStack.Push($srcFull)

$cntNew        = 0
$cntUpdated    = 0
$cntCurrent    = 0
$cntLocalNewer = 0
$cntErr        = 0

while ($dirStack.Count -gt 0) {
    $currentDir = $dirStack.Pop()
    try {
        $dirInfo = New-Object System.IO.DirectoryInfo $currentDir
        foreach ($subDir in $dirInfo.GetDirectories()) {
            if (-not $excludeDirs.Contains($subDir.Name)) {
                $dirStack.Push($subDir.FullName)
            }
        }
        foreach ($fileInfo in $dirInfo.GetFiles()) {
            if (($fileInfo.Name -ne $self) -and ($fileInfo.Name -ne '.sync_source_path')) {
                $srcFiles.Add($fileInfo)
            }
        }
    } catch {
        $cntErr++
        $scanErr = '  [ERROR    ] Scan failed in ' + $currentDir + ' : ' + $_.Exception.Message
        Write-Host $scanErr -ForegroundColor Red
        Write-SyncLog $scanErr
    }
}

$total = $srcFiles.Count
if ($total -eq 0) {
    Write-Host '[!] No files found in source folder.' -ForegroundColor Yellow
    Write-SyncLog '[WARN] No files found in source folder.'
    if ($cntErr -gt 0) { exit 1 }
    exit 0
}

Write-Host ('[3/4] Comparing content (Older / Current / Newer) for ' + $total + ' files...') -ForegroundColor Cyan

$idx = 0
foreach ($sf in $srcFiles) {
    $idx++
    $rel    = $sf.FullName.Substring($srcPrefix.Length)
    $dfPath = Join-Path $destFull $rel
    $pct    = [int](($idx * 100) / $total)

    Write-Progress -Activity 'DELTA SYNTH Smart Project Sync' -Status ('[' + $idx + '/' + $total + '] ' + $rel) -PercentComplete $pct

    try {
        if (-not (Test-Path -LiteralPath $dfPath -PathType Leaf)) {
            $parent = Split-Path -Parent $dfPath
            if (-not (Test-Path -LiteralPath $parent -PathType Container)) {
                New-Item -ItemType Directory -Path $parent -Force | Out-Null
            }
            Copy-Item -LiteralPath $sf.FullName -Destination $dfPath -Force
            (Get-Item -LiteralPath $dfPath).LastWriteTimeUtc = $sf.LastWriteTimeUtc
            $cntNew++
            $msg = '  [NEW      ] ' + $rel + ' (New file -> Copied)'
            Write-Host $msg -ForegroundColor Green
            Write-SyncLog $msg
            continue
        }

        $df = Get-Item -LiteralPath $dfPath
        $sameContent = $false

        # Check file size first for speed, then verify SHA-256 when sizes match
        if ($sf.Length -eq $df.Length) {
            $sh = (Get-FileHash -LiteralPath $sf.FullName -Algorithm SHA256).Hash
            $dh = (Get-FileHash -LiteralPath $df.FullName -Algorithm SHA256).Hash
            if ($sh -eq $dh) {
                $sameContent = $true
            }
        }

        if ($sameContent) {
            $cntCurrent++
            Write-Host ('  [CURRENT  ] ' + $rel + ' (Up-to-date -> Skipped)') -ForegroundColor DarkGray
        } elseif ($sf.LastWriteTimeUtc -ge $df.LastWriteTimeUtc) {
            if ($df.IsReadOnly) {
                $df.IsReadOnly = $false
            }
            Copy-Item -LiteralPath $sf.FullName -Destination $dfPath -Force
            (Get-Item -LiteralPath $dfPath).LastWriteTimeUtc = $sf.LastWriteTimeUtc
            $cntUpdated++
            $msg = '  [UPDATED  ] ' + $rel + ' (Source newer -> Replaced in-place)'
            Write-Host $msg -ForegroundColor Yellow
            Write-SyncLog $msg
        } else {
            $cntLocalNewer++
            $msg = '  [LOCAL-NEW] ' + $rel + ' (Local newer -> Skipped)'
            Write-Host $msg -ForegroundColor Magenta
            Write-SyncLog $msg
        }
    } catch {
        $cntErr++
        $msg = '  [ERROR    ] ' + $rel + ' : ' + $_.Exception.Message
        Write-Host $msg -ForegroundColor Red
        Write-SyncLog $msg
    }
}

Write-Progress -Activity 'DELTA SYNTH Smart Project Sync' -Completed
$stopwatch.Stop()
$endTime = Get-Date
$elapsed = $stopwatch.Elapsed.ToString('hh\:mm\:ss\.ff')

Write-Host ''
Write-Host '======================================================================' -ForegroundColor White
Write-Host '[4/4] Sync Complete Summary' -ForegroundColor Cyan
Write-Host ('  - Start -> End Time              : ' + $startTime.ToString('HH:mm:ss') + ' -> ' + $endTime.ToString('HH:mm:ss') + ' (' + $elapsed + ')') -ForegroundColor Gray
Write-Host ('  - New files added (NEW)          : ' + $cntNew) -ForegroundColor Green
Write-Host ('  - Replaced in-place (UPDATED)    : ' + $cntUpdated) -ForegroundColor Yellow
Write-Host ('  - Already identical (CURRENT)    : ' + $cntCurrent) -ForegroundColor Gray
Write-Host ('  - Local file newer (LOCAL-NEW)   : ' + $cntLocalNewer) -ForegroundColor Magenta
Write-Host ('  - Errors (ERRORS)                : ' + $cntErr) -ForegroundColor Red
Write-Host '======================================================================' -ForegroundColor White

Write-SyncLog ('[DONE] NEW=' + $cntNew + ' | UPDATED=' + $cntUpdated + ' | CURRENT=' + $cntCurrent + ' | LOCAL-NEW=' + $cntLocalNewer + ' | ERRORS=' + $cntErr + ' | Elapsed=' + $elapsed)

if ($cntErr -gt 0) {
    exit 1
}
exit 0