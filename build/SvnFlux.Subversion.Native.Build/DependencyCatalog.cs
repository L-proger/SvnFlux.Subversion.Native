using System.Text.Json;

namespace SvnFlux.Subversion.Native.Build;

internal static class DependencyCatalog {
    private sealed record Pins(string SubversionVersion, string SubversionCommit, Dictionary<string, SourceArchive> Archives);
    private static readonly Pins Sources = LoadPins();

    private static Pins LoadPins() {
        using var stream = typeof(DependencyCatalog).Assembly.GetManifestResourceStream("sources.json")
            ?? throw new InvalidOperationException("Missing source manifest.");
        return JsonSerializer.Deserialize<Pins>(stream) ?? throw new InvalidDataException("Invalid source manifest.");
    }

    public static string SubversionVersion => Sources.SubversionVersion;
    public static string SubversionCommit => Sources.SubversionCommit;
    public static SourceArchive Zlib => Sources.Archives[nameof(Zlib)];
    public static SourceArchive Sqlite => Sources.Archives[nameof(Sqlite)];
    public static SourceArchive Apr => Sources.Archives[nameof(Apr)];
    public static SourceArchive AprUtil => Sources.Archives[nameof(AprUtil)];
    public static SourceArchive Serf => Sources.Archives[nameof(Serf)];
    public static SourceArchive Expat => Sources.Archives[nameof(Expat)];
    public static SourceArchive Subversion => Sources.Archives[nameof(Subversion)];
    public static SourceArchive[] All => [.. Sources.Archives.Values];

    // OpenSSL comes from the pinned NuGet package, not from a source archive.
    public const string OpenSslPackageName = "openssl-native";
    public const string OpenSslVersion = "3.5.5";
    public const string SConsVersion = "4.10.1";
    public const string SharpCompressVersion = "0.49.1";
}

internal sealed record SourceArchive(string DirectoryName, string Url, string FileName, string Sha256, bool ExtractIntoNamedDirectory = false);
