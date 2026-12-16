<#
.SYNOPSIS
    Captures DPI-aware runtime screenshots of MuGenAI (including WebView2 GPU surfaces)
    into docs\screenshots\ for README documentation.
#>
param(
    [int]$WaitSeconds = 8
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class MuGenAIScreenCapture
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
}
"@

# DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
[void][MuGenAIScreenCapture]::SetProcessDpiAwarenessContext([IntPtr](-4))

$rootDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$distDir = Join-Path $rootDir 'dist\win-x64'
$exePath = Join-Path $distDir 'MuGenAI.exe'
$dataDir = Join-Path $distDir 'data'
$settingsPath = Join-Path $dataDir 'settings.json'
$windowStatePath = Join-Path $dataDir 'window-state.json'
$outDir = Join-Path $rootDir 'docs\screenshots'

if (-not (Test-Path $exePath)) {
    throw "Executable not found: $exePath. Run build.bat first."
}

New-Item -ItemType Directory -Force -Path $dataDir | Out-Null
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function Stop-MuGenAI {
    Get-Process -Name 'MuGenAI' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 600
}

function Save-Shot {
    param(
        [string]$FileName,
        [string]$ActiveService,
        [bool]$SplitView,
        [bool]$ShowLiveLogs
    )

    Stop-MuGenAI

    $settingsObj = [ordered]@{
        ActiveService = $ActiveService
        SplitView = $SplitView
        CloseToTray = $false
        StartMinimized = $false
        ShowLiveLogs = $ShowLiveLogs
        EnableGlobalHotkey = $true
        GlobalHotkeyGesture = 'Ctrl+Alt+M'
        CheckUpdatesOnStartup = $false
        EnableSoundNotifications = $true
        ZoomMuse = 1.0
        ZoomGemini = 1.0
    }
    $windowObj = [ordered]@{
        X = $null
        Y = $null
        Width = 1280
        Height = 820
        IsMaximized = $false
    }

    [System.IO.File]::WriteAllText($settingsPath, ($settingsObj | ConvertTo-Json -Depth 4), [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText($windowStatePath, ($windowObj | ConvertTo-Json -Depth 4), [System.Text.UTF8Encoding]::new($false))

    $proc = Start-Process -FilePath $exePath -WorkingDirectory $distDir -PassThru
    Start-Sleep -Seconds $WaitSeconds

    $hwnd = [IntPtr]::Zero
    for ($i = 0; $i -lt 20; $i++) {
        $proc.Refresh()
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) {
            $hwnd = $proc.MainWindowHandle
            break
        }
        Start-Sleep -Milliseconds 250
    }

    if ($hwnd -eq [IntPtr]::Zero) {
        throw "Could not find MuGenAI window handle for $FileName."
    }

    [void][MuGenAIScreenCapture]::ShowWindow($hwnd, 9)
    # HWND_TOPMOST (-1) | SWP_NOMOVE (0x0002) | SWP_NOSIZE (0x0001) | SWP_SHOWWINDOW (0x0040)
    [void][MuGenAIScreenCapture]::SetWindowPos($hwnd, [IntPtr](-1), 0, 0, 0, 0, 0x0043)
    [void][MuGenAIScreenCapture]::SetForegroundWindow($hwnd)
    Start-Sleep -Milliseconds 900

    $rect = New-Object MuGenAIScreenCapture+RECT
    [void][MuGenAIScreenCapture]::GetWindowRect($hwnd, [ref]$rect)
    $w = $rect.Right - $rect.Left
    $h = $rect.Bottom - $rect.Top

    if ($w -le 0 -or $h -le 0) {
        throw "Invalid window bounds ($w x $h) for $FileName."
    }

    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $gfx = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $gfx.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bmp.Size)
        $target = Join-Path $outDir $FileName
        $bmp.Save($target, [System.Drawing.Imaging.ImageFormat]::Png)
        $kb = [Math]::Round(((Get-Item $target).Length / 1KB), 1)
        Write-Host "Captured $FileName (${w}x${h}, ${kb} KB)"
    }
    finally {
        # HWND_NOTOPMOST (-2)
        [void][MuGenAIScreenCapture]::SetWindowPos($hwnd, [IntPtr](-2), 0, 0, 0, 0, 0x0043)
        $gfx.Dispose()
        $bmp.Dispose()
    }
}

try {
    Save-Shot -FileName 'muse.png' -ActiveService 'Muse' -SplitView $false -ShowLiveLogs $false
    Save-Shot -FileName 'gemini.png' -ActiveService 'Gemini' -SplitView $false -ShowLiveLogs $false
    Save-Shot -FileName 'split.png' -ActiveService 'Muse' -SplitView $true -ShowLiveLogs $false
    Save-Shot -FileName 'live-logs.png' -ActiveService 'Muse' -SplitView $false -ShowLiveLogs $true
}
finally {
    Stop-MuGenAI
    # Restore clean default settings
    $defaultSettings = [ordered]@{
        ActiveService = 'Muse'
        SplitView = $false
        CloseToTray = $true
        StartMinimized = $false
        ShowLiveLogs = $false
        EnableGlobalHotkey = $true
        GlobalHotkeyGesture = 'Ctrl+Alt+M'
        CheckUpdatesOnStartup = $true
        EnableSoundNotifications = $true
        ZoomMuse = 1.0
        ZoomGemini = 1.0
    }
    [System.IO.File]::WriteAllText($settingsPath, ($defaultSettings | ConvertTo-Json -Depth 4), [System.Text.UTF8Encoding]::new($false))
}
