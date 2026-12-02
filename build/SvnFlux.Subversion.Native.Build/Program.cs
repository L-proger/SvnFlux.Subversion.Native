using SvnFlux.Subversion.Native.Build;

var repositoryRoot = FindRepositoryRoot(AppContext.BaseDirectory);

// Strict argument parsing: unknown options, missing values, and incompatible modes are rejected.
var skipDependencies = false;
var noPack = false;
var exportSdk = false;
var exportSdkOnly = false;
string? version = null;
string? rid = null;

for (var index = 0; index < args.Length; index++) {
    var argument = args[index];
    switch (argument.ToLowerInvariant()) {
        case "--skip-dependencies":
            skipDependencies = Once(skipDependencies, argument);
            break;
        case "--no-pack":
            noPack = Once(noPack, argument);
            break;
        case "--export-sdk":
            exportSdk = Once(exportSdk, argument);
            break;
        case "--export-sdk-only":
            exportSdkOnly = Once(exportSdkOnly, argument);
            break;
        case "--version":
        case "--rid": {
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal)) {
                throw new ArgumentException($"{argument} requires a value.");
            }
            if (argument.Equals("--version", StringComparison.OrdinalIgnoreCase)) {
                if (version is not null) {
                    throw new ArgumentException($"--version was specified more than once.");
                }
                version = args[++index];
            } else {
                if (rid is not null) {
                    throw new ArgumentException($"--rid was specified more than once.");
                }
                rid = args[++index];
            }
            break;
        }
        default:
            throw new ArgumentException($"Unknown option '{argument}'. Supported: --rid, --version, --skip-dependencies, --no-pack, --export-sdk, --export-sdk-only.");
    }
}

bool Once(bool seen, string option) {
    if (seen) {
        throw new ArgumentException($"'{option}' was specified more than once.");
    }
    return true;
}

if (exportSdkOnly && exportSdk) {
    throw new ArgumentException("--export-sdk-only already performs the full SDK export; do not combine the two modes.");
}

var target = BuildTarget.Parse(rid ?? "win-x64");
var builder = new NativeBuilder(repositoryRoot, target, skipDependencies);

try {
    if (exportSdkOnly) {
        // Export from a verified completed build without compiling or packing anything.
        builder.RequireCompatibleReceipt();
        SdkExporter.Export(builder, NativeBuildResult.Load(builder.CacheReceiptPath), RequireSdkVersion(version));
    } else {
        var result = await builder.BuildAsync(CancellationToken.None);
        if (!noPack) {
            builder.Pack(version);
        }
        if (exportSdk) {
            SdkExporter.Export(builder, result, RequireSdkVersion(version));
        }
    }
    return 0;
} catch (Exception exception) {
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static string RequireSdkVersion(string? version) {
    if (string.IsNullOrWhiteSpace(version)) {
        throw new ArgumentException("SDK export requires an explicit --version. Local prerelease builds should pass an explicit version marked as local, for example 1.16.0-dev.local.1.");
    }
    return version!;
}

static string FindRepositoryRoot(string start) {
    for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent) {
        if (File.Exists(Path.Combine(directory.FullName, "SvnFlux.Subversion.Native.slnx"))) {
            return directory.FullName;
        }
    }
    throw new InvalidOperationException("Could not find the SvnFlux repository root.");
}
