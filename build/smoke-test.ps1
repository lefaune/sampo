# Installs Sampo with its installer, starts it, takes screenshots, then uninstalls it, checking each step.
# For CI on a Windows runner: it changes the wallpaper and writes to %LOCALAPPDATA%\Sampo.
#
#   pwsh build/smoke-test.ps1 -Installer artifacts\Sampo-1.0.0-setup-x64.exe -Screenshots artifacts\screenshots
param(
    [Parameter(Mandatory)] [string] $Installer,
    [string] $Screenshots = "artifacts\screenshots"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $env:LOCALAPPDATA "Programs\Sampo"
$exe = Join-Path $app "Sampo.exe"
$data = Join-Path $env:LOCALAPPDATA "Sampo"
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"

function Check([bool] $condition, [string] $what) {
    if (-not $condition) {
        # What Windows and Sampo know about a crash.
        $crashLog = Join-Path $data "crash.log"
        if (Test-Path $crashLog) { Write-Host "--- crash.log"; Get-Content $crashLog | Write-Host }
        Write-Host "--- recent application errors"
        Get-WinEvent -FilterHashtable @{ LogName = "Application"; Level = 2; StartTime = (Get-Date).AddMinutes(-10) } -ErrorAction SilentlyContinue |
            Select-Object -First 5 | ForEach-Object { Write-Host "[$($_.ProviderName)] $($_.Message)" }
        throw "FAILED: $what"
    }
    Write-Host "ok: $what"
}

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT rect, int size);
}
"@
[Win]::SetProcessDPIAware() | Out-Null

# 1. Install, silently, as a user would with the default choices.
$setup = Start-Process $Installer -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/LOG=$env:TEMP\sampo-setup.log" -Wait -PassThru
Check ($setup.ExitCode -eq 0) "installer exits with 0 (got $($setup.ExitCode))"
Check (Test-Path $exe) "Sampo.exe is installed in $app"
Check (Test-Path (Join-Path $app "unins000.exe")) "the uninstaller is installed"
$run = (Get-ItemProperty $runKey -ErrorAction SilentlyContinue).Sampo
Check ($run -eq "`"$exe`" --tray") "start with Windows is registered ($run)"
Check ((Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu\Programs" -Filter "Sampo.lnk" -Recurse).Count -ge 1) "the Start menu shortcut exists"

# 2. Images and settings for the screenshots: sample wallpapers, English, changes on demand.
$samples = Join-Path $env:TEMP "sampo-samples"
python -m pip install --quiet pillow
python (Join-Path $root "tools\art\sampo_art.py") samples $samples 18
dotnet run --project (Join-Path $root "src\Sampo.Cli") --configuration Release -- add $samples
dotnet run --project (Join-Path $root "src\Sampo.Cli") --configuration Release -- config mode on-demand
$settingsFile = Join-Path $data "settings.json"
$settings = Get-Content $settingsFile -Raw | ConvertFrom-Json
$settings.ui.language = "en"

function Set-Theme([string] $theme) {
    $settings.ui.theme = $theme
    $settings | ConvertTo-Json -Depth 20 | Set-Content $settingsFile -Encoding utf8
}

# 3. Start the installed app on each page and take a picture of its window.
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force -ErrorAction Stop } catch { Write-Host "Screen resolution left as it is: $_" }
New-Item -ItemType Directory -Force $Screenshots | Out-Null

function Shoot([string] $page, [string] $theme) {
    Set-Theme $theme
    $process = Start-Process $exe -ArgumentList "--page", $page -PassThru
    $deadline = (Get-Date).AddSeconds(30)
    do {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
        if ($process.HasExited) { Check $false "Sampo is running ($page, $theme), exit code $($process.ExitCode)" }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline)
    $handle = $process.MainWindowHandle
    Check ($handle -ne [IntPtr]::Zero) "Sampo shows its window ($page, $theme)"
    [Win]::SetWindowPos($handle, [IntPtr]::Zero, 40, 40, 0, 0, 0x0001 -bor 0x0004) | Out-Null  # move only
    [Win]::SetForegroundWindow($handle) | Out-Null
    Start-Sleep -Seconds 6  # thumbnails load, animations end

    $rect = New-Object Win+RECT
    # The frame without its invisible resize border.
    if ([Win]::DwmGetWindowAttribute($handle, 9, [ref] $rect, 16) -ne 0) { [Win]::GetWindowRect($handle, [ref] $rect) | Out-Null }
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size)
    $file = Join-Path $Screenshots "$page-$theme.png"
    $bitmap.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose(); $bitmap.Dispose()
    Write-Host "screenshot: $file ($width x $height)"

    # 4. --quit ends the running Sampo, as the installer and the uninstaller do.
    $quit = Start-Process $exe -ArgumentList "--quit" -Wait -PassThru
    Check ($quit.ExitCode -eq 0) "Sampo.exe --quit exits with 0"
    Check ($process.WaitForExit(15000)) "the running Sampo quits on --quit"
}

Shoot "gallery" "dark"
Shoot "gallery" "light"
Shoot "monitors" "dark"
Shoot "rotation" "dark"
Shoot "settings" "dark"

# 4b. A 4K PNG (the case of a black desktop on Windows 11) reaches Windows as a JPEG sized to the screen.
$pngFolder = Join-Path $env:TEMP "sampo-png"
New-Item -ItemType Directory -Force $pngFolder | Out-Null
$png = Join-Path $pngFolder "render-4k.png"
python -c "from PIL import Image; n = Image.effect_noise((3840, 2160), 60); Image.merge('RGBA', (n, n.rotate(180), n.transpose(0), Image.new('L', n.size, 255))).save(r'$png')"
dotnet run --project (Join-Path $root "src\Sampo.Cli") --configuration Release -- remove $samples
dotnet run --project (Join-Path $root "src\Sampo.Cli") --configuration Release -- add $pngFolder
$process = Start-Process $exe -ArgumentList "--tray" -WorkingDirectory 'C:\Windows\System32' -PassThru
Start-Sleep -Seconds 15  # scan, then the change at logon after a few seconds
$process.Refresh()
$exitDetail = if ($process.HasExited) { " (exit code 0x{0:X8})" -f $process.ExitCode } else { "" }
Check (-not $process.HasExited) "Sampo --tray keeps running$exitDetail"
Check ($process.MainWindowHandle -eq [IntPtr]::Zero) "Sampo --tray starts with no window"
$converted = @(Get-ChildItem (Join-Path $data "wallpapers") -Filter *.jpg -ErrorAction SilentlyContinue)
Get-Content (Join-Path $data "sampo.log") -ErrorAction SilentlyContinue | Write-Host
Check ($converted.Count -eq 1) "the PNG was converted to one JPEG"
Add-Type -AssemblyName System.Drawing
$jpeg = [System.Drawing.Image]::FromFile($converted[0].FullName)
Write-Host "converted: $($jpeg.Width) x $($jpeg.Height), $($converted[0].Length) bytes"
Check ($jpeg.RawFormat.Equals([System.Drawing.Imaging.ImageFormat]::Jpeg)) "the converted file is a JPEG"
Check ($jpeg.Width -le 3840 -and $jpeg.Width -ge 1 -and $jpeg.Height -ge 1) "the JPEG is no larger than the PNG"
$jpeg.Dispose()

$wake = Start-Process $exe -PassThru
Check ($wake.WaitForExit(15000)) "a second launch while running in tray ends at once"
$deadline = (Get-Date).AddSeconds(15)
do {
    Start-Sleep -Milliseconds 500
    $process.Refresh()
    if ($process.HasExited) { Check $false ("Sampo stays running when woken from tray (exit code 0x{0:X8})" -f $process.ExitCode) }
} while ($process.MainWindowHandle -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline)
Check ($process.MainWindowHandle -ne [IntPtr]::Zero) "waking a --tray instance creates and shows its window"
Start-Sleep -Seconds 4  # gallery thumbnails finish loading off the UI thread
$process.Refresh()
$wakeDetail = if ($process.HasExited) { " (exit code 0x{0:X8})" -f $process.ExitCode } else { "" }
Check (-not $process.HasExited) "Sampo stays running after gallery thumbnails load$wakeDetail"

$quit = Start-Process $exe -ArgumentList "--quit" -Wait -PassThru
Check ($process.WaitForExit(15000)) "Sampo quits after the PNG test"

# 5. A second launch shows the first one instead of starting another.
$first = Start-Process $exe -PassThru
Start-Sleep -Seconds 8
$second = Start-Process $exe -PassThru
Check ($second.WaitForExit(15000)) "a second Sampo ends at once"
Check (-not $first.HasExited) "the first Sampo keeps running"
Check (-not (Test-Path (Join-Path $data "crash.log"))) "no crash.log was written"

# 6. Uninstall while Sampo runs: the uninstaller must close it and clean up.
$uninstall = Start-Process (Join-Path $app "unins000.exe") -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART" -Wait -PassThru
Check ($uninstall.ExitCode -eq 0) "uninstaller exits with 0 (got $($uninstall.ExitCode))"
Check ($first.WaitForExit(15000)) "the uninstaller closed the running Sampo"
$deadline = (Get-Date).AddSeconds(30)
while ((Test-Path $exe) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }  # the uninstaller finishes in a child process
Check (-not (Test-Path $exe)) "Sampo.exe is removed"
Check ($null -eq (Get-ItemProperty $runKey -ErrorAction SilentlyContinue).Sampo) "start with Windows is removed"
Check (Test-Path $settingsFile) "a silent uninstall keeps the settings"
Write-Host "Smoke test passed."
