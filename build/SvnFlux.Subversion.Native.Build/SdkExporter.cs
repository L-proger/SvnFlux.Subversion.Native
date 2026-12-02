using System.IO.Compression;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace SvnFlux.Subversion.Native.Build;

/// <summary>
/// Builds the SDK staging tree from install trees described by the build receipt (never from the
/// runtime-only NuGet layout), writes manifest, copies CMake package files, validates the result
/// and packs a deterministic ZIP. Missing pieces are hard errors — nothing is ever fetched from
/// an installed TortoiseSVN, system PATH, or a developer's SDK.
/// </summary>
internal static class SdkExporter {
    public static void Export(NativeBuilder builder, NativeBuildResult buildResult, string sdkVersion) {
        var target = buildResult.Target;
        if (target.Rid != builder.Target.Rid) {
            throw new InvalidOperationException($"Build receipt targets '{target.Rid}' but the builder targets '{builder.Target.Rid}'.");
        }
        // Empty provenance fields and placeholders are hard errors, never silent defaults.
        RequireNotEmpty(sdkVersion, "sdkVersion");
        RequireNotEmpty(buildResult.Identity.ProducerCommit, "producerCommit");
        RequireNotEmpty(buildResult.Identity.CompilerVersion, "compilerVersion");
        RequireNotEmpty(buildResult.Identity.CmakeVersion, "cmakeVersion");
        RequireNotEmpty(buildResult.Identity.RecipeFingerprint, "recipeFingerprint");
        RequireNotEmpty(buildResult.Subversion.Version, "subversion.version");
        RequireNotEmpty(buildResult.Subversion.Commit, "subversion.commit");

        var staging = Infrastructure.FreshDirectory(builder.BuildRoot, "sdk-staging");
        try {
            CopyHeaders(buildResult, staging);
            var importLibraries = CopyImportLibraries(buildResult, staging);
            var runtimeFiles = CopyRuntime(buildResult, staging);
            CopyLicenses(builder.RepositoryRoot, buildResult, staging);
            CopyCMakePackage(builder, staging);

            var manifest = new SdkManifest {
                SdkVersion = sdkVersion,
                ArtifactId = target.ArtifactId,
                ProducerCommit = buildResult.Identity.ProducerCommit,
                SourceState = buildResult.Identity.SourceState,
                BuildTimestamp = buildResult.CompletedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                Subversion = buildResult.Subversion,
                Target = new ManifestTarget { Os = target.Os, Architecture = target.Architecture, Abi = target.Abi },
                Build = new ManifestBuild {
                    Configuration = target.Configuration,
                    Crt = target.Crt,
                    Toolset = target.ToolsetProfile,
                    CompilerVersion = buildResult.Identity.CompilerVersion,
                    WindowsSdkVersion = buildResult.Identity.WindowsSdkVersion,
                    CmakeVersion = buildResult.Identity.CmakeVersion,
                    RecipeFingerprint = buildResult.Identity.RecipeFingerprint
                },
                Dependencies = buildResult.Dependencies,
                Capabilities = BuildCapabilities(),
                CMake = new ManifestCMake {
                    PackageName = SdkLayout.CMakePackageName,
                    RelativeDirectory = SdkLayout.CMakeRelativeDirectory,
                    PublicTargets = SdkLayout.PublicComponents.Select(component => $"{SdkLayout.CMakePackageName}::{component.Target}").ToList()
                },
                Runtime = new ManifestRuntime {
                    Files = runtimeFiles,
                    SystemPrerequisites = WindowsPrerequisites()
                }
            };
            File.WriteAllText(Path.Combine(staging, SdkLayout.ReadmeName), BuildReadme(manifest));
            manifest.PayloadFiles = EnumeratePayload(staging).ToList();
            Validate(staging, importLibraries, runtimeFiles);

            // manifest.json is written last and is not part of payloadFiles.
            File.WriteAllText(Path.Combine(staging, SdkLayout.ManifestName), JsonSerializer.Serialize(manifest, SdkJson.Indented));

            var packageDirectory = Path.Combine(builder.ArtifactsRoot, "sdk", sdkVersion);
            var destination = Path.Combine(packageDirectory, target.ArtifactId);
            if (Directory.Exists(destination)) {
                Directory.Delete(destination, true);
            }
            Directory.CreateDirectory(packageDirectory);
            MoveDirectory(staging, destination);
            Console.WriteLine($"SDK staging: {destination}");

            var zipPath = PackageZip(builder, destination, sdkVersion);
            Console.WriteLine($"SDK archive: {zipPath}");
        } finally {
            if (Directory.Exists(staging)) {
                Directory.Delete(staging, true);
            }
        }
    }

    // Headers: public SVN C headers (subversion-1/, without the private C++ svnxx binding),
    // APR/APR-util public+generated trees as installed, Serf headers kept for completeness of
    // the runtime story but not advertised as public SDK components.
    private static void CopyHeaders(NativeBuildResult buildResult, string staging) {
        foreach (var component in buildResult.Components) {
            switch (component.Name) {
                case "subversion": {
                    var include = Path.Combine(component.InstallDirectory, "include", "subversion-1");
                    CopyHeaderTree(include, Path.Combine(staging, SdkLayout.IncludeDirectory, "subversion-1"), "*.h", excludeDirectories: ["svnxx"]);
                    break;
                }
                case "apr": {
                    // Installed layout exposes both include/ (flat) and include/apr-1/ (identical
                    // copies); the SDK publishes the conventional apr-1/ directory.
                    var include = Path.Combine(component.InstallDirectory, "include", "apr-1");
                    CopyHeaderTree(include, Path.Combine(staging, SdkLayout.IncludeDirectory, "apr-1"), "*.h");
                    break;
                }
                case "serf": {
                    var include = Path.Combine(component.InstallDirectory, "include", "serf-1");
                    CopyHeaderTree(include, Path.Combine(staging, SdkLayout.IncludeDirectory, "serf-1"), "*.h");
                    break;
                }
                case "expat": {
                    var include = Path.Combine(component.InstallDirectory, "include");
                    CopyHeaderTree(include, Path.Combine(staging, SdkLayout.IncludeDirectory, "expat"), "*.h");
                    break;
                }
                case "zlib": {
                    var include = Path.Combine(component.InstallDirectory, "include");
                    CopyHeaderTree(include, Path.Combine(staging, SdkLayout.IncludeDirectory, "zlib"), "*.h");
                    break;
                }
                case DependencyCatalog.OpenSslPackageName: {
                    // OpenSSL headers are shipped under a private path so consumers cannot
                    // accidentally pick them over their own OpenSSL.
                    var include = Path.Combine(component.InstallDirectory, "include");
                    CopyHeaderTree(include, Path.Combine(staging, SdkLayout.IncludeDirectory, "openssl-native"), "*.h");
                    break;
                }
            }
        }
    }

    private static void RequireNotEmpty(string? value, string field) {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("unknown", StringComparison.OrdinalIgnoreCase) || value.Contains("<", StringComparison.Ordinal)) {
            throw new InvalidOperationException($"Provenance field '{field}' is empty or a placeholder ('{value}'); refusing to export an SDK whose identity is not fully known.");
        }
    }

    private static void CopyHeaderTree(string source, string destination, string pattern, string[]? excludeDirectories = null) {
        if (!Directory.Exists(source)) {
            throw new InvalidOperationException($"Expected headers under {source} were not produced by the build.");
        }
        foreach (var file in Directory.EnumerateFiles(source, pattern, SearchOption.AllDirectories)) {
            var relative = Path.GetRelativePath(source, file);
            if (excludeDirectories is not null && relative.Split(Path.DirectorySeparatorChar).Any(part => excludeDirectories.Contains(part, StringComparer.OrdinalIgnoreCase))) {
                continue;
            }
            var targetPath = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
            File.Copy(file, targetPath, true);
        }
    }

    private static List<string> CopyImportLibraries(NativeBuildResult buildResult, string staging) {
        var copied = new List<string>();
        var libDirectory = Path.Combine(staging, SdkLayout.LibDirectory);
        Directory.CreateDirectory(libDirectory);
        foreach (var (target, importLibrary, runtimeDll) in SdkLayout.PublicComponents) {
            var source = FindLibrary(buildResult, importLibrary);
            // A public component is only valid when its import library matches the runtime DLL.
            var companion = FindRuntimeDll(buildResult, runtimeDll);
            CopyIdenticalFile(source, Path.Combine(libDirectory, importLibrary));
            copied.Add(importLibrary);
            _ = companion;
        }
        return copied;
    }

    /// <summary>
    /// Runtime closure: everything a consumer must place next to its executable for the public
    /// components to load — verified by the smoke test later, not by claiming full module coverage.
    /// Internal RA/FS modules are included even though consumers do not link against them.
    /// </summary>
    private static List<ManifestPayloadFile> CopyRuntime(NativeBuildResult buildResult, string staging) {
        var runtimeSource = buildResult.RuntimeDirectory;
        if (!Directory.Exists(runtimeSource)) {
            throw new InvalidOperationException($"Native runtime directory {runtimeSource} does not exist.");
        }
        var bin = Path.Combine(staging, SdkLayout.BinDirectory);
        Directory.CreateDirectory(bin);
        foreach (var file in Directory.EnumerateFiles(runtimeSource, "*.dll")) {
            File.Copy(file, Path.Combine(bin, Path.GetFileName(file)), overwrite: true);
        }
        return EnumeratePayloadDirectory(bin, SdkLayout.BinDirectory);
    }

    private static void CopyLicenses(string repositoryRoot, NativeBuildResult buildResult, string staging) {
        var licenses = Path.Combine(staging, SdkLayout.LicensesDirectory);
        Directory.CreateDirectory(licenses);
        foreach (var name in new[] { "SQLite.txt", "LZ4.LICENSE.txt", "utf8proc.LICENSE.txt" }) {
            File.Copy(Path.Combine(repositoryRoot, "packaging", "licenses", name), Path.Combine(licenses, name));
        }
        var sourcesRoot = buildResult.SourcesDirectory;
        var copied = 0;
        foreach (var archive in DependencyCatalog.All) {
            var source = Path.Combine(sourcesRoot, archive.DirectoryName);
            foreach (var name in new[] { "LICENSE", "NOTICE", "COPYING", "LICENSE.md" }) {
                var candidate = Path.Combine(source, name);
                if (File.Exists(candidate)) {
                    File.Copy(candidate, Path.Combine(licenses, $"{archive.DirectoryName}.{name}"));
                    copied++;
                }
            }
        }
        foreach (var (name, file) in new[] {
            ($"{DependencyCatalog.OpenSslPackageName}-{DependencyCatalog.OpenSslVersion}", Path.Combine(AppContext.BaseDirectory, "tools", "openssl", "license.txt"))
        }) {
            if (File.Exists(file)) {
                File.Copy(file, Path.Combine(licenses, name + ".txt"));
                copied++;
            }
        }
        if (copied == 0) {
            throw new InvalidOperationException("No license files were found for the distributed components.");
        }
        // MIT license of this packager does not replace component licenses; it is added alongside.
        var repositoryLicense = Path.Combine(Directory.GetCurrentDirectory(), "LICENSE");
        var fromBuilder = Path.Combine(AppContext.BaseDirectory, "LICENSE");
        var license = File.Exists(repositoryLicense) ? repositoryLicense : File.Exists(fromBuilder) ? fromBuilder : null;
        if (license is not null) {
            File.Copy(license, Path.Combine(licenses, "SvnFlux.Subversion.Native.MIT.txt"), true);
        }
    }

    private static void CopyCMakePackage(NativeBuilder builder, string staging) {
        var templateRoot = Path.Combine(builder.RepositoryRoot, "packaging", "cmake");
        var targetDirectory = Path.Combine(staging, SdkLayout.CMakeRelativeDirectory);
        Directory.CreateDirectory(targetDirectory);
        foreach (var name in new[] { "SvnFluxNativeConfig.cmake", "SvnFluxNativeTargets.cmake", "SvnFluxNativeRuntime.cmake" }) {
            var source = Path.Combine(templateRoot, name);
            if (!File.Exists(source)) {
                throw new InvalidOperationException($"CMake package file {name} is missing under {templateRoot}.");
            }
            File.Copy(source, Path.Combine(targetDirectory, name), true);
        }
    }

    private static string FindLibrary(NativeBuildResult buildResult, string fileName) {
        var candidates = buildResult.Components
            .Select(component => Path.Combine(component.InstallDirectory, "lib", fileName))
            .Where(File.Exists)
            .ToList();
        if (candidates.Count == 0) {
            throw new InvalidOperationException($"Required import library {fileName} was not installed by any component.");
        }
        if (candidates.Count > 1) {
            var hashes = candidates.Select(Infrastructure.Sha256File).Distinct().ToList();
            if (hashes.Count > 1) {
                throw new InvalidOperationException($"{fileName} exists in multiple install trees with different bytes: {string.Join(", ", candidates)}. Refusing to pick one.");
            }
        }
        return candidates[0];
    }

    private static string FindRuntimeDll(NativeBuildResult buildResult, string fileName) {
        var path = Path.Combine(buildResult.RuntimeDirectory, fileName);
        if (!File.Exists(path)) {
            throw new InvalidOperationException($"Runtime DLL {fileName} is missing from {buildResult.RuntimeDirectory}.");
        }
        return path;
    }

    private static void CopyIdenticalFile(string source, string destination) {
        if (File.Exists(destination) && Infrastructure.Sha256File(source) == Infrastructure.Sha256File(destination)) {
            return;
        }
        File.Copy(source, destination, true);
    }

    private static ManifestCapabilities BuildCapabilities() {
        // Capabilities describe the build configuration, not integration test results.
        return new ManifestCapabilities {
            Transports = ["ra_local (file://)", "ra_serf (http/https with OpenSSL)", "ra_svn (svn://)"],
            AuthProviders = ["simple prompt (callback provided by the consumer)", "username (basic)", "ssl client cert", "ssh (only if an SSH RA module was built; not part of this configuration)"],
            Tls = "OpenSSL 3.x via pinned openssl-native (libssl-3/libcrypto-3)"
        };
    }

    private static List<string> WindowsPrerequisites() => [
        "Visual C++ runtime for the toolset recorded in this manifest (VC runtime 14.x, /MD).",
        "Windows API sets normally present on supported Windows versions (UCRT)."
    ];

    private static void Validate(string staging, List<string> importLibraries, List<ManifestPayloadFile> runtimeFiles) {
        var clientHeader = Path.Combine(staging, SdkLayout.IncludeDirectory, "subversion-1", "svn_client.h");
        if (!File.Exists(clientHeader)) {
            throw new InvalidOperationException("SDK is missing the public svn_client.h header.");
        }
        foreach (var (_, importLibrary, runtimeDll) in SdkLayout.PublicComponents) {
            if (!File.Exists(Path.Combine(staging, SdkLayout.LibDirectory, importLibrary))) {
                throw new InvalidOperationException($"SDK is missing import library {importLibrary}.");
            }
            if (!File.Exists(Path.Combine(staging, SdkLayout.BinDirectory, runtimeDll))) {
                throw new InvalidOperationException($"SDK is missing runtime DLL {runtimeDll}.");
            }
        }
        if (Directory.GetFiles(Path.Combine(staging, SdkLayout.IncludeDirectory, "apr-1"), "*.h").Length == 0) {
            throw new InvalidOperationException("SDK is missing APR headers.");
        }
        if (runtimeFiles.Count == 0) {
            throw new InvalidOperationException("SDK runtime set is empty.");
        }
    }

    private static IEnumerable<ManifestPayloadFile> EnumeratePayload(string staging) =>
        EnumeratePayloadDirectory(staging, "").Where(file => !file.RelativePath.Equals(SdkLayout.ManifestName, StringComparison.OrdinalIgnoreCase));

    private static List<ManifestPayloadFile> EnumeratePayloadDirectory(string root, string prefix) {
        var files = new List<ManifestPayloadFile>();
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (prefix.Length > 0) {
                relative = $"{prefix}/{relative}";
            }
            var info = new FileInfo(file);
            files.Add(new ManifestPayloadFile { RelativePath = relative, Size = info.Length, Sha256 = Infrastructure.Sha256File(file) });
        }
        files.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        return files;
    }

    /// <summary>
    /// Deterministic ZIP: stable file order, fixed timestamps, fixed compression level. Re-packing
    /// the same staging tree yields byte-identical bytes.
    /// </summary>
    public static string PackageZip(NativeBuilder builder, string sdkDirectory, string sdkVersion) {
        var packageDirectory = Path.Combine(builder.ArtifactsRoot, "sdk-packages");
        Directory.CreateDirectory(packageDirectory);
        var zipPath = Path.Combine(packageDirectory, SdkLayout.ArchiveName(sdkVersion, builder.Target.ArtifactId));
        var temporary = zipPath + ".tmp";
        using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create)) {
            var entries = Directory.EnumerateFiles(sdkDirectory, "*", SearchOption.AllDirectories)
                .OrderBy(file => Path.GetRelativePath(sdkDirectory, file).Replace('\\', '/'), StringComparer.Ordinal);
            foreach (var file in entries) {
                var relative = Path.GetRelativePath(sdkDirectory, file).Replace('\\', '/');
                var entry = archive.CreateEntry(relative, CompressionLevel.Optimal);
                // Fixed timestamp so repacking the same tree is reproducible.
                entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var entryStream = entry.Open();
                using var stream = File.OpenRead(file);
                stream.CopyTo(entryStream);
            }
        }
        File.Move(temporary, zipPath, true);
        var sha = Infrastructure.Sha256File(zipPath);
        var info = new FileInfo(zipPath);
        Console.WriteLine($"SDK ZIP SHA-256: {sha}");
        Console.WriteLine($"SDK ZIP size: {info.Length}");
        // Checksum sidecar covers the final published bytes.
        File.WriteAllText(zipPath + ".sha256", $"{sha}  {Path.GetFileName(zipPath)}{Newline}");
        return zipPath;
    }

    private static void MoveDirectory(string source, string destination) {
        CopyDirectory(source, destination);
        Directory.Delete(source, true);
    }

    private static void CopyDirectory(string source, string destination) {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories)) {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        }
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(file, target, true);
        }
    }

    private static string Newline => Environment.NewLine;

    private static string BuildReadme(SdkManifest manifest) {
        var builder = new StringBuilder();
        builder.AppendLine($"# SvnFluxNative SDK {manifest.SdkVersion} ({manifest.ArtifactId})");
        builder.AppendLine();
        builder.AppendLine($"Subversion {manifest.Subversion.Version} @ {manifest.Subversion.Commit}");
        builder.AppendLine($"Toolset: {manifest.Build.Toolset}, compiler {manifest.Build.CompilerVersion}, CRT /{manifest.Build.Crt}, configuration {manifest.Build.Configuration}.");
        builder.AppendLine();
        builder.AppendLine("Consume with CMake:");
        builder.AppendLine();
        builder.AppendLine("```cmake");
        builder.AppendLine("find_package(SvnFluxNative CONFIG REQUIRED)");
        builder.AppendLine("target_link_libraries(myapp PRIVATE SvnFluxNative::Client SvnFluxNative::Subr SvnFluxNative::Apr)");
        builder.AppendLine("svnflux_native_deploy_runtime(TARGET myapp)");
        builder.AppendLine("```");
        builder.AppendLine();
        builder.AppendLine("Runtime DLLs must sit next to the executable (or another default DLL search location).");
        builder.AppendLine("The Visual C++ runtime for the recorded toolset is a system prerequisite.");
        builder.AppendLine();
        builder.AppendLine("Verification levels for published artifacts (build, package check, C++ smoke) are recorded in");
        builder.AppendLine("the release index next to the download URL, never inside this ZIP.");
        builder.AppendLine("HTTPS/authentication and full SVN operations were not tested in this release and are not implied.");
        return builder.ToString();
    }
}
