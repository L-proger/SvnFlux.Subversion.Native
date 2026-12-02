#!/usr/bin/env bash
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
package=$(realpath "$1")
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
cp "$root/tests/linux-package/Program.cs" "$root/tests/linux-package/Smoke.csproj" "$work/"
version=$(python3 - "$package" "$root/packaging/licenses" <<'PY'
import sys, zipfile
from pathlib import Path
from xml.etree import ElementTree as ET
with zipfile.ZipFile(sys.argv[1]) as pkg:
    for path in Path(sys.argv[2]).glob("*.txt"):
        assert pkg.read("licenses/" + path.name) == path.read_bytes(), path.name
    assert pkg.read("LICENSE.txt")
    spec = next(name for name in pkg.namelist() if name.endswith(".nuspec"))
    print(ET.fromstring(pkg.read(spec)).findtext("{*}metadata/{*}version"))
PY
)
svn_version=$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["SubversionVersion"])' "$root/packaging/sources.json")
# Restore from this exact archive, including on a machine with older cached builds.
mkdir "$work/feed"
cp "$package" "$work/feed/"
cd "$work"
dotnet restore Smoke.csproj --source "$work/feed" --packages "$work/packages" -p:TestPackageVersion="$version"
dotnet run --project Smoke.csproj --no-restore -p:TestPackageVersion="$version" -- "$work/repository" "$svn_version"
