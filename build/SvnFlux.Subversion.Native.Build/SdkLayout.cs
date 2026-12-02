namespace SvnFlux.Subversion.Native.Build;

/// <summary>
/// Fixed SDK directory contract and the public component list for v1.
/// The runtime file set stays format-agnostic (relative paths with '/'), ready for later
/// platforms where entries may become .so files, modules, symlinks or data files.
/// </summary>
internal static class SdkLayout {
    public const string IncludeDirectory = "include";
    public const string LibDirectory = "lib";
    public const string BinDirectory = "bin";
    public const string LicensesDirectory = "licenses";
    public const string ManifestName = "manifest.json";
    public const string ReadmeName = "README-SDK.md";
    public const string CMakePackageName = "SvnFluxNative";
    public const string CMakeRelativeDirectory = "lib/cmake/SvnFluxNative";

    public static string ArchiveName(string sdkVersion, string artifactId) => $"SvnFluxNative-{sdkVersion}-{artifactId}.zip";

    /// <summary>Logical public components: name → import library + runtime DLL (same base name).</summary>
    public static (string Target, string ImportLibrary, string RuntimeDll)[] PublicComponents => [
        ("Apr", "libapr-1.lib", "libapr-1.dll"),
        ("AprUtil", "libaprutil-1.lib", "libaprutil-1.dll"),
        ("Subr", "libsvn_subr-1.lib", "libsvn_subr-1.dll"),
        ("Delta", "libsvn_delta-1.lib", "libsvn_delta-1.dll"),
        ("Diff", "libsvn_diff-1.lib", "libsvn_diff-1.dll"),
        ("Wc", "libsvn_wc-1.lib", "libsvn_wc-1.dll"),
        ("Ra", "libsvn_ra-1.lib", "libsvn_ra-1.dll"),
        ("Client", "libsvn_client-1.lib", "libsvn_client-1.dll")
    ];
}
