using System.Runtime.InteropServices;
using SvnFlux.Subversion.Interop;

unsafe {
    var expected = Version.Parse(args[1]);
    var version = libsvn_client_1.svn_client_version();
    if ((version->major, version->minor, version->patch) != (expected.Major, expected.Minor, expected.Build))
        throw new InvalidOperationException("Loaded a different version of Subversion.");

    if (libapr_1.apr_initialize() != 0)
        throw new InvalidOperationException("apr_initialize failed.");
    apr_pool_t* pool = null;
    var path = Marshal.StringToCoTaskMemUTF8(args[0]);
    try {
        if (libapr_1.apr_pool_create_ex(&pool, null, null, null) != 0)
            throw new InvalidOperationException("Could not create an APR pool.");
        svn_repos_t* repo;
        Check(libsvn_repos_1.svn_repos_create(&repo, (sbyte*)path, null, null, null, null, pool));
        nint youngest;
        Check(libsvn_fs_1.svn_fs_youngest_rev(&youngest, libsvn_repos_1.svn_repos_fs(repo), pool));
        if (youngest != 0) throw new InvalidOperationException($"Expected r0, got r{youngest}.");
        var maps = File.ReadAllLines("/proc/self/maps");
        var module = maps.First(line => line.Contains("/libsvn_repos-1.so.0", StringComparison.Ordinal));
        if (!module.Contains(AppContext.BaseDirectory, StringComparison.Ordinal))
            throw new InvalidOperationException($"Unexpected SVN library location: {module}");
        Console.WriteLine($"Subversion {expected}, FSFS r{youngest}, loaded from the NuGet package.");
    } finally {
        Marshal.FreeCoTaskMem(path);
        if (pool != null) libapr_1.apr_pool_destroy(pool);
        libapr_1.apr_terminate();
    }
}

static unsafe void Check(svn_error_t* error) {
    if (error == null) return;
    var message = Marshal.PtrToStringUTF8((nint)error->message);
    libsvn_subr_1.svn_error_clear(error);
    throw new InvalidOperationException(message);
}
