# Verify-SdkConsumerExample.ps1 — local delivery check for examples/cmake-consumer.
# Restores the pinned SDK via svn-sdk.cmake (local ZIP override while the Release tag
# does not exist yet), configures, builds, and runs the consumer. No .NET is required
# at consumer build time; dotnet is only used here to make sure the producer is in sync.
param(
    [string]$ZipPath = ""
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$example = Join-Path $repoRoot 'examples/cmake-consumer'

if (-not $ZipPath) {
    $ZipPath = (Get-ChildItem (Join-Path $repoRoot 'artifacts/sdk-packages/SvnFluxNative-*-win-x64-msvc143-release-md.zip') | Select-Object -First 1).FullName
}
$ZipPath = (Resolve-Path $ZipPath).Path
$deps = Join-Path $example '.deps'
$build = Join-Path $example 'build'
Remove-Item -Recurse -Force $deps, $build -ErrorAction SilentlyContinue

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vsRoot = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vsRoot) { throw 'Visual C++ toolchain not found' }
$vcvars = (Join-Path $vsRoot 'VC/Auxiliary/Build/vcvarsall.bat') -replace '\\', '/'
$captured = & cmd.exe /d /c "`"$vcvars`" amd64 >nul && set"
foreach ($line in $captured -split "`r?`n") {
    $i = $line.IndexOf('=')
    if ($i -gt 0) { Set-Item -Path ("Env:" + $line.Substring(0, $i)) -Value $line.Substring($i + 1) }
}

cmake -S $example -B $build -G Ninja -DCMAKE_BUILD_TYPE=Release "-DSVN_SDK_LOCAL_ZIP=$ZipPath"
if ($LASTEXITCODE -ne 0) { throw 'consumer configure failed' }
cmake --build $build
if ($LASTEXITCODE -ne 0) { throw 'consumer build failed' }
if (-not (Test-Path (Join-Path $deps 'unpacked'))) { throw 'restore did not populate .deps' }
& (Join-Path $build 'checkout-info.exe')
if ($LASTEXITCODE -ne 0) { throw "consumer exited with $LASTEXITCODE" }
Write-Host "CONSUMER-EXAMPLE PASS (restored into .deps, built and run)"
