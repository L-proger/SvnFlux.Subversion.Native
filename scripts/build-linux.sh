#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ "$(uname -sm)" != 'Linux x86_64' ]]; then
    echo 'The linux-x64 package requires a native x86-64 Linux build.' >&2
    exit 1
fi
python3 scripts/build-linux-native.py
dotnet tool restore
dotnet run --project build/SvnFlux.Subversion.Bindings -c Release -- linux-x64
dotnet build src/SvnFlux.Subversion.Interop.linux-x64 -c Release
version_args=()
if [[ $# -gt 0 ]]; then version_args+=("-p:PackageVersion=$1"); fi
dotnet pack src/SvnFlux.Subversion.Native.linux-x64 -c Release "${version_args[@]}" --output artifacts/packages
