# SvnFlux.Subversion.Native

Personal build infrastructure for experimenting with native Apache Subversion libraries from C#. It is public and can be useful to others, but makes no promises about support, compatibility, release cadence, or production readiness.

The repository produces three RID-specific NuGet packages, for `win-x64`, `win-arm64` and `linux-x64`. Each contains native libraries and an independently generated public `SvnFlux.Subversion.dll` P/Invoke API.

All builds use the official Apache Subversion **1.15.0** source archive. The source URLs, SHA-256 hashes and upstream tag commit are recorded in `packaging/sources.json`. The packages carry component licenses and attribution under `licenses/`. Windows bundles OpenSSL from the pinned NuGet package. Linux uses the distribution's OpenSSL 3 runtime.

Pinned dependencies: APR 1.7.6, APR-util 1.6.3, Serf 1.3.10, zlib 1.3.2, SQLite 3.53.3, Expat 2.8.2, OpenSSL 3.5.5, SCons 4.10.1, and SharpCompress 0.49.1.

## Windows build

Prerequisites: Visual Studio 2022 with C++, CMake, Ninja and Python 3. SCons is installed into the local build cache automatically. OpenSSL headers, import libraries, and runtime DLLs come from the pinned `openssl-native` NuGet package, so Perl and NASM are not required.

```powershell
dotnet run --project build/SvnFlux.Subversion.Native.Build -c Release -- --no-pack
dotnet tool restore
./scripts/Generate-Bindings.ps1 -Rid win-x64
dotnet build src/SvnFlux.Subversion.Interop.win-x64 -c Release
dotnet pack src/SvnFlux.Subversion.Native.win-x64 -c Release --output artifacts/packages
```

Pass `--rid win-arm64` to cross-compile for Windows ARM64. `win-x64` is the default.

The result is `artifacts/packages/SvnFlux.Subversion.Native.<rid>.<version>.nupkg`. Pass `--rid win-arm64` to the native build and the matching later commands for ARM64. Use `--skip-dependencies` to reuse an existing dependency build.

Validate a completed build with:

```powershell
./scripts/Verify-NativeBuild.ps1 -Rid win-x64
./scripts/Verify-NativeBuild.ps1 -Rid win-arm64
```

## Ubuntu build

Release packages are built on x86-64 Ubuntu 24.04 with the .NET 10 SDK. To build and test locally on Ubuntu (including WSL), run these commands from a Linux filesystem checkout:

```sh
sudo apt-get install build-essential cmake ninja-build pkg-config scons patchelf libssl-dev
bash scripts/build-linux.sh 1.15.0-local
bash scripts/verify-linux.sh artifacts/packages/SvnFlux.Subversion.Native.linux-x64.1.15.0-local.nupkg
```

The Linux package carries SVN, APR, APR-util, Serf, Expat and zlib. SQLite is compiled into SVN. The dynamic loader resolves bundled dependencies next to each library. Build on the oldest supported distribution to retain glibc compatibility. The smoke test restores the package into an empty cache, creates a repository through its C# bindings and reads revision zero.

## Generate Windows bindings

After building both native targets and restoring the local .NET tools, generate the two independent P/Invoke wrappers with:

```powershell
./scripts/Generate-Bindings.ps1
```

The generator parses the public SVN/APR headers separately for each RID and uses `dumpbin /exports` to assign every generated function to its exact DLL. Each interop project gets one function file per DLL plus its own platform-specific types. Generated files are build outputs and are not committed. CI regenerates them immediately after building each RID's native DLLs. Export diagnostics are written below `.build/<rid>/bindings`.

## Packages and tags

Release tags have the form `svn-<NuGetVersion>`. For example, tag `svn-1.15.0-build.20261202.e49d66e.1` produces three RID packages with version `1.15.0-build.20261202.e49d66e.1`. A tag build publishes them to GitHub Packages; a manually dispatched build publishes only when explicitly requested.

After committing a release-ready state, create and immediately push the next tag with:

```powershell
./scripts/New-ReleaseTag.ps1
```

The script reads the SVN version and pinned commit from `packaging/sources.json`, uses the current UTC date, increments the package revision for matching existing tags, and pushes the annotated tag to `origin`. It refuses to tag a dirty working tree. Use `-WhatIf` to preview the generated tag without creating or pushing it.

Consumers add the GitHub NuGet source and reference the package matching their build RID. Each package contains `lib/net10.0/SvnFlux.Subversion.dll` and its matching `runtimes/<rid>/native` assets. There is no shared API package; platform-specific API differences remain visible to consumers and may be handled with conditional compilation.

Downloaded and compiled trees live below `.build` and are not committed.
