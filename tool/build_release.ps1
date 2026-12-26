<#
.SYNOPSIS
    Build a release build of SEGAio (and optionally the Inno Setup installer).
.DESCRIPTION
    1. Builds native/rust_io.dll via native/build_rust_io.ps1 (skipped
       with -SkipRust). The DLL is deployed to the project root, and
       flutter build copies it next to the executable (see
       windows/runner/CMakeLists.txt).
    2. Runs: flutter build windows --release
    3. With -Installer, locates iscc.exe and compiles installer/setup.iss.
.NOTES
    Run from anywhere; paths are resolved relative to this script.
#>

param(
    [Parameter(Mandatory = $false)]
    [switch]$Installer,
    [Parameter(Mandatory = $false)]
    [switch]$SkipRust,
    # Release version string (e.g. 26.12.27.0); passed to ISCC as /DMyAppVersion.
    [Parameter(Mandatory = $false)]
    [string]$Version,
    # Authenticode-sign SEGAio.exe (before installer) and the installer (after),
    # via tool/sign.ps1. Requires a signing cert: SEGAIO_PFX_BASE64 /
    # SEGAIO_PFX_PASSWORD env secrets in CI, or a local SEGAIO.pfx (gitignored).
    [Parameter(Mandatory = $false)]
    [switch]$Sign
)

$ErrorActionPreference = "Stop"

$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host ">>> Build SEGAio release" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# ======================================================================
# Stage 1: Build rust_io.dll
# ======================================================================

if ($SkipRust) {
    Write-Host ""
    Write-Host ">>> Stage 1: Skipping rust_io.dll build (-SkipRust)." -ForegroundColor Cyan
} else {
    Write-Host ""
    Write-Host ">>> Stage 1: Building rust_io.dll..." -ForegroundColor Cyan

    $rustScript = Join-Path $ProjectRoot "native\build_rust_io.ps1"
    if (-not (Test-Path $rustScript)) {
        Write-Host ""
        Write-Host ">>> ERROR: Rust build script not found at:" -ForegroundColor Red
        Write-Host "    $rustScript" -ForegroundColor Red
        exit 1
    }

    & $rustScript -ProjectRoot $ProjectRoot
    if ($LASTEXITCODE -ne 0) {
        Write-Host ""
        Write-Host ">>> ERROR: rust_io.dll build failed." -ForegroundColor Red
        exit $LASTEXITCODE
    }

    Write-Host "    rust_io.dll built and deployed to project root." -ForegroundColor Green
}

# ======================================================================
# Stage 2: flutter build windows --release
# ======================================================================

Write-Host ""
Write-Host ">>> Stage 2: flutter build windows --release..." -ForegroundColor Cyan

Push-Location $ProjectRoot
try {
    & flutter build windows --release
    if ($LASTEXITCODE -ne 0) {
        Write-Host ""
        Write-Host ">>> ERROR: flutter build failed." -ForegroundColor Red
        exit $LASTEXITCODE
    }
} finally {
    Pop-Location
}

Write-Host "    flutter build done." -ForegroundColor Green

# Stage 2b: Ensure rust_io.dll sits next to the release executable.
# windows/runner/CMakeLists.txt does this via POST_BUILD when present,
# but the windows/ directory is gitignored in this repo, so a fresh
# clone may not have that step -- copy here as a fallback either way.
$releaseDir = Join-Path $ProjectRoot "build\windows\x64\runner\Release"
$releaseDll = Join-Path $releaseDir "rust_io.dll"
$rootDll = Join-Path $ProjectRoot "rust_io.dll"
if (Test-Path $rootDll) {
    if (-not (Test-Path $releaseDll)) {
        Copy-Item -Path $rootDll -Destination $releaseDll -Force
        Write-Host "    Copied rust_io.dll into Release output (fallback)." -ForegroundColor Green
    }
} else {
    Write-Host ""
    Write-Host ">>> WARNING: rust_io.dll not found at project root; the" -ForegroundColor Yellow
    Write-Host "    release build will fail to load the native library." -ForegroundColor Yellow
    Write-Host "    Re-run without -SkipRust to build it." -ForegroundColor Yellow
}

# ======================================================================
# Stage 3: Sign the app executable (optional, before packaging)
# ======================================================================

if ($Sign) {
    Write-Host ""
    Write-Host ">>> Stage 3: Signing SEGAio.exe..." -ForegroundColor Cyan

    $signScript = Join-Path $PSScriptRoot "sign.ps1"
    if (-not (Test-Path $signScript)) {
        Write-Host ""
        Write-Host ">>> ERROR: Signing script not found at:" -ForegroundColor Red
        Write-Host "    $signScript" -ForegroundColor Red
        exit 1
    }

    & $signScript -Path (Join-Path $releaseDir "SEGAio.exe")
    Write-Host "    SEGAio.exe signed." -ForegroundColor Green
}

# ======================================================================
# Stage 4: Inno Setup installer (optional)
# ======================================================================

if ($Installer) {
    Write-Host ""
    Write-Host ">>> Stage 4: Building installer..." -ForegroundColor Cyan

    # Prefer a full Inno Setup install under Program Files over PATH: a
    # Chocolatey ISCC shim (Inno 6, minimal install without extra language
    # files such as ChineseSimplified.isl) would otherwise shadow Inno 7.
    $iscc = $null
    $candidates = @(
        "${env:ProgramFiles}\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )
    foreach ($candidate in $candidates) {
        if (Test-Path $candidate) { $iscc = $candidate; break }
    }

    if (-not $iscc) {
        $cmd = Get-Command iscc.exe -ErrorAction SilentlyContinue
        if ($cmd) { $iscc = $cmd.Source }
    }

    if (-not $iscc) {
        # Fall back to the registered install location (may be on a non-system drive).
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
        Write-Host ""
        Write-Host ">>> ERROR: iscc.exe (Inno Setup compiler) not found." -ForegroundColor Red
        Write-Host "    Looked in PATH, Program Files (Inno Setup 7/6) and the registry." -ForegroundColor Red
        Write-Host "    Install Inno Setup from https://jrsoftware.org/isdl.php" -ForegroundColor Red
        Write-Host "    then re-run this script with -Installer." -ForegroundColor Red
        exit 1
    }

    $issFile = Join-Path $ProjectRoot "installer\setup.iss"
    if (-not (Test-Path $issFile)) {
        Write-Host ""
        Write-Host ">>> ERROR: Installer script not found at:" -ForegroundColor Red
        Write-Host "    $issFile" -ForegroundColor Red
        exit 1
    }

    Write-Host "    Using iscc: $iscc" -ForegroundColor Green
    $isccArgs = @()
    if ($Version) { $isccArgs += "/DMyAppVersion=$Version" }
    & $iscc @isccArgs $issFile
    if ($LASTEXITCODE -ne 0) {
        Write-Host ""
        Write-Host ">>> ERROR: Installer build failed." -ForegroundColor Red
        exit $LASTEXITCODE
    }

    Write-Host "    Installer built." -ForegroundColor Green

    if ($Sign) {
        $installerExe = Get-ChildItem (Join-Path $ProjectRoot "installer") -Filter "SEGAio-Setup-*.exe" -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (-not $installerExe) {
            Write-Host ""
            Write-Host ">>> ERROR: Installer exe not found under installer/ to sign." -ForegroundColor Red
            exit 1
        }
        Write-Host ">>> Signing installer..." -ForegroundColor Cyan
        & $signScript -Path $installerExe.FullName
        Write-Host "    Installer signed." -ForegroundColor Green
    }
}

# ======================================================================
# Done
# ======================================================================

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host ">>> Done: release build completed successfully." -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host ""
