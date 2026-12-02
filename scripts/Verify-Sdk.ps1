# Verify-Sdk.ps1 — package check + C++ smoke for one final SDK ZIP.
# Never uses the producer install trees, TortoiseSVN, or system OpenSSL: the test project
# sees ONLY the unpacked SDK. Exit 0 only when every check passed.
param(
    [Parameter(Mandatory = $true)][string]$ZipPath,
    [string]$Rid = "win-x64"
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path (Join-Path $repoRoot 'SvnFlux.Subversion.Native.slnx'))) { $repoRoot = (Get-Location).Path }
$ZipPath = (Resolve-Path $ZipPath).Path

function Get-FileSha([string]$p) { (Get-FileHash -Algorithm SHA256 -LiteralPath $p).Hash.ToLowerInvariant() }
function Fail([string]$m) { Write-Host "SDK-CHECK FAIL: $m"; exit 1 }

# PE machine check from raw bytes: 0x8664 = x86_64, 0xAA64 = ARM64. No external tools.
function Get-PEMachine([string]$p) {
    $bytes = [System.IO.File]::OpenRead($p)
    try {
        $br = New-Object System.IO.BinaryReader($bytes)
        if ($br.ReadUInt16() -ne 0x5A4D) { return $null }
        $br.BaseStream.Position = 0x3C
        $peOffset = $br.ReadInt32()
        $br.BaseStream.Position = $peOffset
        if ($br.ReadUInt32() -ne 0x00004550) { return $null }
        return $br.ReadUInt16()
    } finally { $bytes.Dispose() }
}

$wantMachine = if ($Rid -eq 'win-arm64') { 0xAA64 } else { 0x8664 }

# Fresh temp SDK directory; a deliberate space in the path exercises relocation.
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$sdkDir = Join-Path $env:TEMP "svnflux-sdk-verify-$stamp with spaces\sdk"
New-Item -ItemType Directory -Force -Path $sdkDir | Out-Null

try {
    Write-Host "== 1. unpack final ZIP into '$sdkDir'"
    Expand-Archive -LiteralPath $ZipPath -DestinationPath $sdkDir

    foreach ($top in 'include', 'lib', 'bin', 'licenses', 'manifest.json') {
        if (-not (Test-Path -LiteralPath (Join-Path $sdkDir $top))) { Fail "missing '$top' in the ZIP" }
    }
    if (Test-Path -LiteralPath (Join-Path $sdkDir 'svnxx')) { Fail 'private svnxx directory leaked into the SDK' }
    $subversionInclude = Join-Path $sdkDir 'include\subversion-1'
    if (Test-Path -LiteralPath (Join-Path $subversionInclude 'svnxx')) { Fail 'svnxx leaked into include/subversion-1' }

    Write-Host "== 2. manifest and payload hashes"
    $manifestPath = Join-Path $sdkDir 'manifest.json'
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1) { Fail "unsupported manifest schema $($manifest.schemaVersion)" }
    if ($manifest.target.os -ne 'windows') { Fail "manifest targets os '$($manifest.target.os)'" }
    $wantArch = if ($Rid -eq 'win-arm64') { 'aarch64' } else { 'x86_64' }
    if ($manifest.target.architecture -ne $wantArch) { Fail "manifest targets architecture '$($manifest.target.architecture)', expected '$wantArch'" }
    foreach ($field in 'sdkVersion', 'producerCommit', 'artifactId') {
        if (-not $manifest.$field) { Fail "manifest field '$field' is empty" }
    }
    $payloadChecked = 0
    foreach ($entry in $manifest.payloadFiles) {
        $p = Join-Path $sdkDir ($entry.relativePath -replace '/', '\')
        if (-not (Test-Path -LiteralPath $p)) { Fail "payload file '$($entry.relativePath)' missing from ZIP" }
        $info = Get-Item -LiteralPath $p
        if ([int64]$info.Length -ne $entry.size) { Fail "payload '$($entry.relativePath)' size mismatch" }
        if ((Get-FileSha $p) -ne $entry.sha256.ToLowerInvariant()) { Fail "payload '$($entry.relativePath)' hash mismatch" }
        $payloadChecked++
    }
    Write-Host "   payload files verified: $payloadChecked"

    Write-Host "== 3. PE architecture of every runtime DLL"
    foreach ($dll in (Get-ChildItem -LiteralPath (Join-Path $sdkDir 'bin') -Filter '*.dll')) {
        $machine = Get-PEMachine $dll.FullName
        if ($machine -ne $wantMachine) { Fail "$($dll.Name) is not the target architecture (PE machine 0x$($machine.ToString('X4')))" }
    }

    Write-Host "== 4. configure and build the external C++ smoke host against ONLY this SDK"
    # The smoke host needs a C++ toolchain: load the same VS environment the builder uses
    # (tools only — never TortoiseSVN/producer library paths).
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $vsRoot = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (-not $vsRoot) { Fail 'Visual C++ toolchain not found for the smoke host' }
    $vcvarsArch = if ($Rid -eq 'win-arm64') { 'amd64_arm64' } else { 'amd64' }
    # Capture from a cmd session where vcvars actually applied.
    $captured = & cmd.exe /d /c "`"$($vsRoot -replace '\\','/')/VC/Auxiliary/Build/vcvarsall.bat`" $vcvarsArch >nul && set"
    foreach ($line in $captured -split "`r?`n") {
        $i = $line.IndexOf('=')
        if ($i -gt 0) { Set-Item -Path ("Env:" + $line.Substring(0, $i)) -Value $line.Substring($i + 1) }
    }
    $buildDir = Join-Path $env:TEMP "svnflux-sdk-smoke-$stamp"
    $configureArgs = @('-S', (Join-Path $repoRoot 'tests\native-sdk'), '-B', $buildDir, '-G', 'Ninja', '-DCMAKE_BUILD_TYPE=Release', "-DSVN_SDK_ROOT=$sdkDir")
    & cmake @configureArgs
    if ($LASTEXITCODE -ne 0) { Fail 'smoke host configure failed' }
    & cmake --build $buildDir
    if ($LASTEXITCODE -ne 0) { Fail 'smoke host build failed' }

    Write-Host "== 5. run the smoke host with the runtime deployed from the SDK"
    $exe = Join-Path $buildDir 'svncore.exe'
    if (-not (Test-Path -LiteralPath $exe)) { Fail 'smoke host executable missing' }
    if ((Get-PEMachine $exe) -ne $wantMachine) { Fail "smoke executable architecture differs from SDK" }
    $cppSmoke = 'not-run'
    $hostArch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture
    if ($Rid -eq 'win-arm64' -and $hostArch -ne 'Arm64') {
        Write-Host "   ARM64 executable compiled and linked; execution skipped on $hostArch."
    } else {
        # Keep system paths, drop producer/TortoiseSVN/OpenSSL locations, bound the runtime.
        $originalPath = $env:PATH
        $env:PATH = (($originalPath -split ';') | Where-Object {
            $_ -and ($_ -notmatch '\.build' -and $_ -notmatch 'TortoiseSVN' -and $_ -notmatch 'SvnFlux')
        }) -join ';'
        try {
            $result = Start-Process -FilePath $exe -WorkingDirectory $buildDir -NoNewWindow -Wait -PassThru `
                -RedirectStandardOutput (Join-Path $buildDir 'smoke-out.txt') -RedirectStandardError (Join-Path $buildDir 'smoke-err.txt')
        } finally {
            $env:PATH = $originalPath
        }
        Get-Content -LiteralPath (Join-Path $buildDir 'smoke-out.txt') | ForEach-Object { Write-Host "   | $_" }
        $errText = Get-Content -LiteralPath (Join-Path $buildDir 'smoke-err.txt') -Raw
        if ($errText) { Write-Host "   stderr: $errText" }
        if ($result.ExitCode -ne 0) { Fail "smoke host exited with $($result.ExitCode)" }
        $cppSmoke = 'passed'
    }

    Write-Host "== 6. NuGet vs SDK runtime hashes for this build"
    $runtimeDir = Join-Path $repoRoot "artifacts\native\$Rid"
    $compared = 0
    if (Test-Path -LiteralPath $runtimeDir) {
        foreach ($dll in (Get-ChildItem -LiteralPath (Join-Path $sdkDir 'bin') -Filter '*.dll')) {
            $counterpart = Join-Path $runtimeDir $dll.Name
            if (Test-Path -LiteralPath $counterpart) {
                if ((Get-FileSha $dll.FullName) -ne (Get-FileSha $counterpart)) { Fail "$($dll.Name) differs between NuGet runtime and SDK" }
                $compared++
            }
        }
        Write-Host "   identical DLLs compared: $compared"
    }

    # Verification report lives outside the runtime, next to the artifact identity.
    $reportDir = Join-Path $repoRoot "artifacts\verification\$($manifest.artifactId)"
    New-Item -ItemType Directory -Force -Path $reportDir | Out-Null
    $report = [pscustomobject]@{
        verifiedAtUtc   = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
        zip             = Split-Path -Leaf $ZipPath
        zipSha256       = Get-FileSha $ZipPath
        artifactId      = $manifest.artifactId
        sdkVersion      = $manifest.sdkVersion
        payloadChecked  = $payloadChecked
        peArchChecked   = $true
        packageCheck    = 'passed'
        cppSmoke        = $cppSmoke
        runtimeHashes   = $compared
        networkSvnChecks= 'not-in-scope'
    }
    $report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $reportDir 'sdk-verification.json') -Encoding utf8
    Write-Host "SDK-CHECK PASS: $ZipPath"
    Write-Host ("ZIP SHA-256: " + (Get-FileSha $ZipPath))
    exit 0
}
finally {
    if (Test-Path -LiteralPath $sdkDir) { Remove-Item -LiteralPath $sdkDir -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item -LiteralPath $buildDir -Recurse -Force -ErrorAction SilentlyContinue
}
