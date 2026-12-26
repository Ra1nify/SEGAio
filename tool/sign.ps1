<#
.SYNOPSIS
    Authenticode-sign SEGAio binaries with a PFX certificate.

.DESCRIPTION
    Certificate sources, in order:
      1. -PfxPath parameter
      2. SEGAIO_PFX_BASE64 env (base64-encoded .pfx; decoded to a temp file)
      3. SEGAIO.pfx in the repo root, or certs\SEGAIO.pfx (both gitignored)
    Password comes from -PfxPassword or the SEGAIO_PFX_PASSWORD /
    PFX_PASSWORD env vars. In CI the two SEGAIO_* vars are GitHub Actions
    secrets; the .pfx itself must never be committed.

    Timestamp servers are tried in turn; signing without a timestamp still
    succeeds but the signature expires with the certificate.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string[]]$Path,

    # Explicit .pfx path. When omitted, env secret / repo-local defaults apply.
    [string]$PfxPath,

    [string]$PfxPassword = ''
)

$ErrorActionPreference = 'Stop'

$timestampServers = @(
    'http://timestamp.digicert.com',
    'http://timestamp.sectigo.com',
    'http://time.certum.pl',
    'http://timestamp.globalsign.com/tsa/r6advanced1'
)

if ($env:SEGAIO_PFX_PASSWORD) {
    $PfxPassword = $env:SEGAIO_PFX_PASSWORD
} elseif ($env:PFX_PASSWORD) {
    $PfxPassword = $env:PFX_PASSWORD
}

# --- Resolve certificate ---------------------------------------------------

$tempPfxPath = Join-Path $PSScriptRoot 'temp_ci_signing.pfx'
$tempPfxCreated = $false
$signBase = $null
$certObj = $null

try {
    if (-not $PfxPath -and $env:SEGAIO_PFX_BASE64) {
        [System.IO.File]::WriteAllBytes($tempPfxPath, [System.Convert]::FromBase64String($env:SEGAIO_PFX_BASE64.Trim()))
        $PfxPath = $tempPfxPath
        $tempPfxCreated = $true
        Write-Host "Decoded PFX from SEGAIO_PFX_BASE64 env secret." -ForegroundColor Cyan
    }

    if (-not $PfxPath) {
        $candidates = @(
            (Join-Path $PSScriptRoot 'SEGAIO.pfx'),
            (Join-Path $PSScriptRoot 'certs\SEGAIO.pfx')
        )
        foreach ($c in $candidates) {
            if (Test-Path $c) { $PfxPath = $c; break }
        }
    }

    if (-not $PfxPath) {
        throw "No signing certificate found: pass -PfxPath, set SEGAIO_PFX_BASE64, or place SEGAIO.pfx next to this script (gitignored)."
    }
    if (-not (Test-Path $PfxPath)) { throw "Certificate not found: $PfxPath" }

    $resolvedPfx = (Resolve-Path $PfxPath).Path
    try {
        $certObj = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($resolvedPfx, $PfxPassword)
    } catch {
        Write-Warning "Failed to load certificate directly from PFX with given password: $_"
    }

    Write-Host "Signing using PFX: $resolvedPfx" -ForegroundColor Cyan
    $signBase = @('sign', '/f', $resolvedPfx)
    if ($PfxPassword) { $signBase += @('/p', $PfxPassword) }
    $signBase += @('/fd', 'SHA256')

    # --- Locate signtool ---------------------------------------------------

    $pfX86 = [Environment]::GetFolderPath('ProgramFilesX86')
    $pf = [Environment]::GetFolderPath('ProgramFiles')
    $signtool = @(
        (Join-Path $pfX86 'Microsoft SDKs\ClickOnce\SignTool\signtool.exe'),
        (Join-Path $pf 'Microsoft SDKs\ClickOnce\SignTool\signtool.exe'),
        (Join-Path $pfX86 'Windows Kits\10\bin\x64\signtool.exe'),
        (Join-Path $pf 'Windows Kits\10\bin\x64\signtool.exe'),
        (Get-ChildItem (Join-Path $pfX86 'Windows Kits\10\bin') -Filter 'signtool.exe' -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1 -ExpandProperty FullName),
        (Get-ChildItem (Join-Path $pf 'Windows Kits\10\bin') -Filter 'signtool.exe' -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1 -ExpandProperty FullName)
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

    if (-not $signtool) {
        $cmd = Get-Command 'signtool.exe' -ErrorAction SilentlyContinue
        if ($cmd) { $signtool = $cmd.Source }
    }

    if (-not $signtool -and -not $certObj) {
        throw 'Neither signtool.exe nor a valid certificate object could be loaded for signing.'
    }

    # --- Sign each file ------------------------------------------------------

    $failed = @()
    foreach ($pattern in $Path) {
        $files = Get-ChildItem -Path $pattern -File -ErrorAction SilentlyContinue
        if (-not $files) {
            Write-Warning "No file matched: $pattern"
            $failed += $pattern
            continue
        }

        foreach ($file in $files) {
            Write-Host "Signing $($file.Name) ..." -NoNewline
            $signed = $false

            if ($signtool) {
                foreach ($server in $timestampServers) {
                    & $signtool @signBase '/tr' $server '/td' 'SHA256' $file.FullName 2>&1 | Out-Null
                    if ($LASTEXITCODE -eq 0) { $signed = $true; break }
                    Write-Host -NoNewline " [$server unavailable]"
                }
                if (-not $signed) {
                    Write-Host -NoNewline " [no timestamp, signing without]"
                    & $signtool @signBase $file.FullName 2>&1 | Out-Null
                    if ($LASTEXITCODE -eq 0) { $signed = $true }
                }
            }

            if (-not $signed -and $certObj) {
                foreach ($server in $timestampServers) {
                    $sig = Set-AuthenticodeSignature -FilePath $file.FullName -Certificate $certObj -HashAlgorithm 'SHA256' -TimestampServer $server -ErrorAction SilentlyContinue
                    if ($sig.Status -eq 'Valid' -or $sig.Status -eq 'UnknownError') { $signed = $true; break }
                }
                if (-not $signed) {
                    $sig = Set-AuthenticodeSignature -FilePath $file.FullName -Certificate $certObj -HashAlgorithm 'SHA256' -ErrorAction SilentlyContinue
                    if ($sig.Status -eq 'Valid' -or $sig.Status -eq 'UnknownError') { $signed = $true }
                }
            }

            if (-not $signed) {
                Write-Host ' FAILED' -ForegroundColor Red
                $failed += $file.Name
                continue
            }

            $sigCheck = Get-AuthenticodeSignature $file.FullName
            if ($sigCheck.Status -eq 'Valid' -or $sigCheck.Status -eq 'UnknownError') {
                Write-Host " OK ($($sigCheck.Status))" -ForegroundColor Green
            } else {
                Write-Host " signed with status $($sigCheck.Status)" -ForegroundColor Yellow
            }
        }
    }

    if ($failed.Count -gt 0) {
        throw "Signing failed for: $($failed -join ', ')"
    }

    Write-Host 'All files signed successfully.' -ForegroundColor Green
}
finally {
    if ($tempPfxCreated -and (Test-Path $tempPfxPath)) {
        Remove-Item $tempPfxPath -Force -ErrorAction SilentlyContinue
    }
}
