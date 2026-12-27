<#
.SYNOPSIS
    Build SEGAio (WinUI 3, unpackaged) and optionally the Inno Setup installer.

.DESCRIPTION
    Mirrors Gravityless' build.ps1 flow:
      1. Ensure rust_io.dll (builds via native\build_rust_io.ps1 if missing)
      2. dotnet publish (unpackaged, win-x64, framework-dependent)
      3. Remove symbols from the publish dir
      4. Optional Authenticode signing (tool/sign.ps1; SEGAIO_PFX_BASE64 /
         SEGAIO_PFX_PASSWORD env secrets in CI, or local SEGAIO.pfx)
      5. Optional Inno Setup installer (signed afterwards when -Sign)
      6. Portable zip of the publish dir

    Unpackaged WinUI apps still need the Windows App SDK runtime on the
    target machine; the installer/build machines get it from the SDK
    package contents in the publish dir for dev runs, end-user machines
    get it via the installer prerequisite (see installer\setup.iss notes).

.PARAMETER Version
    Release version string (e.g. 26.12.27.00). Defaults to pubspec.yaml
    version stripped of build number, else 2.0.0.

.PARAMETER Sign
    Sign SEGAio.exe / rust_io.dll before packaging and the installer after.

.PARAMETER SkipInstaller
    Skip the Inno Setup step (local dev without ISCC).
#>

[CmdletBinding()]
param(
    [string]$Version,

    [switch]$Sign,

    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }
$appProject = Join-Path $root 'src\SEGAio.App\SEGAio.csproj'
$issScript = Join-Path $root 'installer\setup.iss'
$artifacts = Join-Path $root 'artifacts'
$publishDir = Join-Path $artifacts 'win-x64'
$installerOutDir = Join-Path $artifacts 'installer'

if (-not $Version) {
    $pubspec = Join-Path $root 'pubspec.yaml'
    if (Test-Path $pubspec) {
        $m = Select-String -Path $pubspec -Pattern '^version:\s*([0-9]+(?:\.[0-9]+)+)' | Select-Object -First 1
        if ($m) { $Version = $m.Matches[0].Groups[1].Value }
    }
    if (-not $Version) { $Version = '2.0.0' }
}
Write-Host "SEGAio $Version" -ForegroundColor Cyan

# ---------------------------------------------------------------------------
# 1. rust_io.dll
# ---------------------------------------------------------------------------

$rootDll = Join-Path $root 'rust_io.dll'
if (-not (Test-Path $rootDll)) {
    Write-Host ">>> rust_io.dll missing at root; building via native\build_rust_io.ps1..." -ForegroundColor Cyan
    & (Join-Path $root 'native\build_rust_io.ps1') -ProjectRoot $root
    if ($LASTEXITCODE -ne 0) { throw "rust_io.dll build failed" }
}

# ---------------------------------------------------------------------------
# 2. Publish (unpackaged)
# ---------------------------------------------------------------------------

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Path $installerOutDir -Force | Out-Null

Write-Host "`n=== Publishing win-x64 (unpackaged) ===" -ForegroundColor Cyan
dotnet publish $appProject `
    -c Release -r win-x64 --self-contained false `
    -p:WindowsPackageType=None `
    -p:PublishTrimmed=false `
    -p:PublishReadyToRun=false `
    -p:Version=$Version `
    -o $publishDir --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $appProject" }

# Symbols are not shipped.
Get-ChildItem $publishDir -Filter '*.pdb' -Recurse -ErrorAction SilentlyContinue |
    Remove-Item -Force

# rust_io.dll comes from the repo root (build input); ensure it is in the payload.
if (-not (Test-Path (Join-Path $publishDir 'rust_io.dll'))) {
    Copy-Item $rootDll (Join-Path $publishDir 'rust_io.dll') -Force
}

$signScript = Join-Path $root 'tool\sign.ps1'
if ($Sign) {
    Write-Host "`n=== Signing app binaries ===" -ForegroundColor Cyan
    & $signScript -Path (Join-Path $publishDir 'SEGAio.exe'), (Join-Path $publishDir 'rust_io.dll')
}

# ---------------------------------------------------------------------------
# 3. Installer (optional)
# ---------------------------------------------------------------------------

$setupExe = $null
if (-not $SkipInstaller) {
    $iscc = @(
        "${env:ProgramFiles}\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1

    if (-not $iscc) {
        $iscc = Get-ItemProperty `
            'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', `
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', `
            'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' `
            -ErrorAction SilentlyContinue |
            Where-Object { $_.DisplayName -match 'Inno Setup' -and $_.InstallLocation } |
            ForEach-Object { Join-Path $_.InstallLocation 'ISCC.exe' } |
            Where-Object { Test-Path $_ } |
            Select-Object -First 1
    }
    if (-not $iscc) {
        $cmd = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
        if ($cmd) { $iscc = $cmd.Source }
    }
    if (-not $iscc) { throw 'ISCC.exe not found. Install Inno Setup 6 or 7, or pass -SkipInstaller.' }

    $publishRel = '..\artifacts\win-x64'
    Write-Host "`n=== Building installer ===" -ForegroundColor Cyan
    & $iscc "/DMyAppVersion=$Version" "/DPublishDir=$publishRel" $issScript
    if ($LASTEXITCODE -ne 0) { throw "ISCC failed" }

    $setupExe = Get-ChildItem $installerOutDir -Filter 'SEGAio-Setup-*.exe' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $setupExe) {
        # Inno OutputDir is relative to the script location (installer\).
        $setupExe = Get-ChildItem (Join-Path $root 'installer') -Filter 'SEGAio-Setup-*.exe' -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }
    if (-not $setupExe) { throw 'Installer exe not found after ISCC.' }
    if ($setupExe.DirectoryName -ne $installerOutDir) {
        Move-Item $setupExe.FullName (Join-Path $installerOutDir $setupExe.Name) -Force
        $setupExe = Get-Item (Join-Path $installerOutDir $setupExe.Name)
    }

    if ($Sign) {
        Write-Host "`n=== Signing installer ===" -ForegroundColor Cyan
        & $signScript -Path $setupExe.FullName
    }
}

# ---------------------------------------------------------------------------
# 4. Portable zip
# ---------------------------------------------------------------------------

$zip = Join-Path $artifacts "SEGAio-$Version-windows-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $zip -Force

# ---------------------------------------------------------------------------
# Report
# ---------------------------------------------------------------------------

Write-Host "`n=== Result ===" -ForegroundColor Green
foreach ($f in @($zip, $setupExe?.FullName) | Where-Object { $_ }) {
    $item = Get-Item $f
    $status = if ($Sign) { (Get-AuthenticodeSignature $f).Status } else { 'NotSigned' }
    Write-Host ("  {0,-42} {1,6} MB  {2}" -f $item.Name, [math]::Round($item.Length / 1MB, 2), $status)
}
