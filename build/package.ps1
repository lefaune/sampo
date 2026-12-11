# Builds the Windows app and packs it: an installer (Inno Setup) and a portable zip, in artifacts\.
#
#   pwsh build/package.ps1 -Version 1.0.0
#
# Needs the .NET 8 SDK. Installs Inno Setup with Chocolatey when ISCC.exe is not found.
param(
    [string] $Version = "1.0.1",
    [string] $Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$publish = Join-Path $root "publish\$Runtime"
$artifacts = Join-Path $root "artifacts"
$arch = $Runtime.Split("-")[1]

Remove-Item $publish, $artifacts -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $artifacts | Out-Null

dotnet publish (Join-Path $root "src\Sampo.Desktop\Sampo.Desktop.csproj") `
    --configuration Release `
    -p:Platform=$arch -p:RuntimeIdentifier=$Runtime -p:SelfContained=true `
    -p:Version=$Version `
    --output $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
# The compiled XAML lives in Sampo.pri; without it the app closes at once.
if (-not (Test-Path (Join-Path $publish "Sampo.pri"))) { throw "Sampo.pri is missing from the published app" }

function Find-Iscc {
    $command = Get-Command iscc.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($dir in @("${env:ProgramFiles(x86)}\Inno Setup 6", "$env:ProgramFiles\Inno Setup 6", "$env:LOCALAPPDATA\Programs\Inno Setup 6")) {
        $candidate = Join-Path $dir "ISCC.exe"
        if (Test-Path $candidate) { return $candidate }
    }
    return $null
}

$iscc = Find-Iscc
if (-not $iscc) {
    Write-Host "Inno Setup not found, installing it with Chocolatey"
    choco install innosetup --no-progress -y | Out-Host
    $iscc = Find-Iscc
    if (-not $iscc) { throw "ISCC.exe not found after installing Inno Setup" }
}

& $iscc "/DAppVersion=$Version" "/DSourceDir=$publish" "/DOutputDir=$artifacts" (Join-Path $root "installer\Sampo.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }

Compress-Archive -Path (Join-Path $publish "*") -DestinationPath (Join-Path $artifacts "Sampo-$Version-portable-$arch.zip")

Get-ChildItem $artifacts | Format-Table Name, Length
