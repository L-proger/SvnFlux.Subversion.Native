using System.Text.Json;
using System.Text.Json.Serialization;

namespace SvnFlux.Subversion.Native.Build;

/// <summary>
/// Provenance identity of a completed native build: which producer commit, which toolchain,
/// which dependency inputs, and the recipe fingerprint derived from them.
/// </summary>
internal sealed class BuildIdentity {
    [JsonPropertyName("producerCommit")] public string ProducerCommit { get; set; } = "";
    [JsonPropertyName("sourceState")] public string SourceState { get; set; } = "unknown";
    [JsonPropertyName("producerVersion")] public string ProducerVersion { get; set; } = "";
    [JsonPropertyName("cmakeVersion")] public string CmakeVersion { get; set; } = "";
    [JsonPropertyName("ninjaVersion")] public string NinjaVersion { get; set; } = "";
    [JsonPropertyName("compilerVersion")] public string CompilerVersion { get; set; } = "";
    [JsonPropertyName("windowsSdkVersion")] public string? WindowsSdkVersion { get; set; }
    [JsonPropertyName("sconsVersion")] public string SconsVersion { get; set; } = "";
    [JsonPropertyName("buildOptions")] public List<string> BuildOptions { get; set; } = [];
    [JsonPropertyName("recipeFingerprint")] public string RecipeFingerprint { get; set; } = "";
}

/// <summary>A dependency input: source archive hash or packaged binary origin.</summary>
internal sealed class DependencyEntry {
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("sourceHash")] public string? SourceHash { get; set; }
    [JsonPropertyName("linkage")] public string Linkage { get; set; } = "";
}

/// <summary>An installed component: headers, libraries and DLLs produced by one install tree.</summary>
internal sealed class ComponentInstallation {
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("installDirectory")] public string InstallDirectory { get; set; } = "";
    [JsonPropertyName("headers")] public List<string> Headers { get; set; } = [];
    [JsonPropertyName("importLibraries")] public List<string> ImportLibraries { get; set; } = [];
    [JsonPropertyName("staticLibraries")] public List<string> StaticLibraries { get; set; } = [];
    [JsonPropertyName("runtimeDlls")] public List<string> RuntimeDlls { get; set; } = [];
}

/// <summary>
/// Structured result of the native build stage, written to .build/&lt;rid&gt;/native-build-result.json
/// only after a fully successful build. The SDK exporter consumes this receipt; it never has to
/// guess directories from repository-wide globs.
/// </summary>
internal sealed class NativeBuildResult {
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("completedAt")] public DateTimeOffset CompletedAt { get; set; }
    [JsonPropertyName("target")] public BuildTarget Target { get; set; } = null!;
    [JsonPropertyName("subversion")] public SubversionInfo Subversion { get; set; } = null!;
    [JsonPropertyName("identity")] public BuildIdentity Identity { get; set; } = null!;
    [JsonPropertyName("dependencies")] public List<DependencyEntry> Dependencies { get; set; } = [];
    [JsonPropertyName("components")] public List<ComponentInstallation> Components { get; set; } = [];
    [JsonPropertyName("openSslRoot")] public string OpenSslRoot { get; set; } = "";
    [JsonPropertyName("runtimeDirectory")] public string RuntimeDirectory { get; set; } = "";
    [JsonPropertyName("sourcesDirectory")] public string SourcesDirectory { get; set; } = "";
    [JsonPropertyName("buildRoot")] public string BuildRoot { get; set; } = "";

    public string ReceiptPath(string cacheRoot) => Path.Combine(cacheRoot, Target.Rid, "native-build-result.json");

    public static NativeBuildResult Load(string receiptPath) {
        if (!File.Exists(receiptPath)) {
            throw new InvalidOperationException($"No build receipt at {receiptPath}. Run the native build first.");
        }
        var result = JsonSerializer.Deserialize<NativeBuildResult>(File.ReadAllText(receiptPath));
        if (result is null || result.Components.Count == 0) {
            throw new InvalidOperationException($"The build receipt at {receiptPath} is incomplete.");
        }
        return result;
    }

    /// <summary>Atomic write: a partial build never leaves a receipt claiming success.</summary>
    public void Save(string cacheRoot) {
        var path = ReceiptPath(cacheRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, path, true);
    }

    /// <summary>
    /// Validates that a completed receipt can be reused (for --skip-dependencies and --export-sdk-only):
    /// same target and same recipe fingerprint. Returns null when compatible, otherwise the mismatch
    /// description with a rebuild instruction.
    /// </summary>
    public static string? CompatibilityError(NativeBuildResult receipt, BuildTarget target, string expectedFingerprint) {
        if (receipt.Target.Rid != target.Rid) {
            return $"Build receipt targets '{receipt.Target.Rid}' but '{target.Rid}' was requested.";
        }
        if (receipt.Identity.RecipeFingerprint != expectedFingerprint) {
            return "The build recipe or dependency inputs changed since the recorded build.\n" +
                   $"  recorded: {receipt.Identity.RecipeFingerprint}\n" +
                   $"  expected: {expectedFingerprint}\n" +
                   "Rebuild without --skip-dependencies so the install trees match the current recipe.";
        }
        return null;
    }
}

internal sealed class SubversionInfo {
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("commit")] public string Commit { get; set; } = "";
}
