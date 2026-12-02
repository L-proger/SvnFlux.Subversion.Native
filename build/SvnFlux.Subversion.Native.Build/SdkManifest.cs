using System.Text.Json;
using System.Text.Json.Serialization;

namespace SvnFlux.Subversion.Native.Build;

/// <summary>
/// manifest.json inside the SDK: composition, provenance, platform, capabilities and payload hashes.
/// payloadFiles intentionally excludes manifest.json itself; ZIP integrity is recorded externally.
/// </summary>
internal sealed class SdkManifest {
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = SdkManifestConstants.SchemaVersion;
    [JsonPropertyName("sdkVersion")] public string SdkVersion { get; set; } = "";
    [JsonPropertyName("artifactId")] public string ArtifactId { get; set; } = "";
    [JsonPropertyName("producerCommit")] public string ProducerCommit { get; set; } = "";
    [JsonPropertyName("sourceState")] public string SourceState { get; set; } = "";
    [JsonPropertyName("buildTimestamp")] public string BuildTimestamp { get; set; } = "";
    [JsonPropertyName("subversion")] public SubversionInfo Subversion { get; set; } = new();
    [JsonPropertyName("target")] public ManifestTarget Target { get; set; } = new();
    [JsonPropertyName("build")] public ManifestBuild Build { get; set; } = new();
    [JsonPropertyName("dependencies")] public List<DependencyEntry> Dependencies { get; set; } = [];
    [JsonPropertyName("capabilities")] public ManifestCapabilities Capabilities { get; set; } = new();
    [JsonPropertyName("cmake")] public ManifestCMake CMake { get; set; } = new();
    [JsonPropertyName("runtime")] public ManifestRuntime Runtime { get; set; } = new();
    [JsonPropertyName("payloadFiles")] public List<ManifestPayloadFile> PayloadFiles { get; set; } = [];
    [JsonPropertyName("verification")] public ManifestVerification Verification { get; set; } = new();
}

internal sealed class ManifestTarget {
    [JsonPropertyName("os")] public string Os { get; set; } = "";
    [JsonPropertyName("architecture")] public string Architecture { get; set; } = "";
    [JsonPropertyName("abi")] public string Abi { get; set; } = "";
}

internal sealed class ManifestBuild {
    [JsonPropertyName("configuration")] public string Configuration { get; set; } = "";
    [JsonPropertyName("crt")] public string Crt { get; set; } = "";
    [JsonPropertyName("toolset")] public string Toolset { get; set; } = "";
    [JsonPropertyName("compilerVersion")] public string CompilerVersion { get; set; } = "";
    [JsonPropertyName("windowsSdkVersion")] public string? WindowsSdkVersion { get; set; }
    [JsonPropertyName("cmakeVersion")] public string CmakeVersion { get; set; } = "";
    [JsonPropertyName("recipeFingerprint")] public string RecipeFingerprint { get; set; } = "";
}

internal sealed class ManifestCapabilities {
    [JsonPropertyName("transports")] public List<string> Transports { get; set; } = [];
    [JsonPropertyName("authProviders")] public List<string> AuthProviders { get; set; } = [];
    [JsonPropertyName("tls")] public string Tls { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "included-by-build-configuration; not integration-tested";
}

internal sealed class ManifestCMake {
    [JsonPropertyName("packageName")] public string PackageName { get; set; } = SdkLayout.CMakePackageName;
    [JsonPropertyName("relativeDirectory")] public string RelativeDirectory { get; set; } = SdkLayout.CMakeRelativeDirectory;
    [JsonPropertyName("publicTargets")] public List<string> PublicTargets { get; set; } = [];
}

internal sealed class ManifestRuntime {
    [JsonPropertyName("files")] public List<ManifestPayloadFile> Files { get; set; } = [];
    [JsonPropertyName("systemPrerequisites")] public List<string> SystemPrerequisites { get; set; } = [];
}

internal sealed class ManifestPayloadFile {
    [JsonPropertyName("relativePath")] public string RelativePath { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = "";
}

/// <summary>What was actually checked for this artifact; the absence of a category is explicit.</summary>
internal sealed class ManifestVerification {
    [JsonPropertyName("build")] public string Build { get; set; } = "passed";
    [JsonPropertyName("packageCheck")] public string PackageCheck { get; set; } = "not-run";
    [JsonPropertyName("cppSmoke")] public string CppSmoke { get; set; } = "not-run";
    [JsonPropertyName("dotnetPInvokeSmoke")] public string DotnetPInvokeSmoke { get; set; } = "not-in-scope";
    [JsonPropertyName("networkSvnChecks")] public string NetworkSvnChecks { get; set; } = "not-in-scope";
    [JsonPropertyName("runtimeSmoke")] public string RuntimeSmoke { get; set; } = "not-run";
}

internal static class SdkManifestConstants {
    public const int SchemaVersion = 1;
}

internal static class SdkJson {
    public static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
}
