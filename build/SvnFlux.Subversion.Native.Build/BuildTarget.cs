namespace SvnFlux.Subversion.Native.Build;

/// <summary>
/// Target characteristics. OS/architecture/ABI/configuration are platform-neutral and
/// shape the SDK contract; VcVarsArchitecture, SconsArchitecture and OpenSslDllSuffix are
/// Windows implementation details only.
/// </summary>
internal sealed record BuildTarget(string Rid, string Os, string Architecture, string Abi, string Configuration, string Crt, string ToolsetProfile, string VcVarsArchitecture, string SconsArchitecture, string OpenSslDllSuffix) {
    public static BuildTarget Parse(string rid) => rid.ToLowerInvariant() switch {
        "win-x64" => new("win-x64", "windows", "x86_64", "msvc", "Release", "MD", "msvc143", "amd64", "X64", "x64"),
        "win-arm64" => new("win-arm64", "windows", "aarch64", "msvc", "Release", "MD", "msvc143", "amd64_arm64", "ARM64", "arm64"),
        _ => throw new ArgumentException($"Unsupported RID '{rid}'. Supported values: win-x64, win-arm64.", nameof(rid))
    };

    /// <summary>SDK artifact identity: platform + verified toolchain profile + configuration.</summary>
    public string ArtifactId => $"{Rid}-{ToolsetProfile}-{Configuration.ToLowerInvariant()}-{Crt.ToLowerInvariant()}";
}
