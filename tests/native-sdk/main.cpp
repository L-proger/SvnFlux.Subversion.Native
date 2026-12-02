// SvnFluxNative SDK smoke host (v1).
// Proves: public headers compile, declared DLLs load, basic init/teardown works,
// and a client context can be created without touching the developer's config.
// It does NOT test checkout/commit/merge, HTTPS, or authentication — see docs/native-sdk.md.
//
// Initialization order mirrors the upstream `svn` command-line client
// (subversion/svn/svn.c of the pinned source commit).

#include <stdio.h>
#include <stdlib.h>

#include <apr.h>
#include <apr_pools.h>
#include <apr_version.h>

#include <svn_cmdline.h>
#include <svn_config.h>
#include <svn_dirent_uri.h>
#include <svn_error.h>
#include <svn_pools.h>
#include <svn_ra.h>
#include <svn_types.h>
#include <svn_utf.h>
#include <svn_version.h>
#include <svn_client.h>

static apr_pool_t *g_pool = nullptr;

static int report_svn_error(const char *stage, svn_error_t *error) {
    char buffer[1024];
    if (error) {
        const char *message = svn_err_best_message(error, buffer, sizeof(buffer));
        fprintf(stderr, "SMOKE-FAIL [%s]: %s\n", stage, message ? message : "(no message)");
        svn_error_clear(error);
    } else {
        fprintf(stderr, "SMOKE-FAIL [%s]: (null error)\n", stage);
    }
    return 70;
}

#define CHECK(stage, call)                          \
    do {                                            \
        svn_error_t *error__ = (call);              \
        if (error__) {                              \
            return report_svn_error(stage, error__); \
        }                                           \
    } while (0)

int main(void) {
    // The upstream client uses svn_cmdline_init; it performs APR initialization
    // plus console/cancellation setup for this pinned source.
    if (svn_cmdline_init("svnflux-sdk-smoke", stderr) != EXIT_SUCCESS) {
        fprintf(stderr, "SMOKE-FAIL [svn_cmdline_init]\n");
        return 71;
    }
    int exit_code = 0;

    // Same pool bootstrap as the upstream client: a mutexless allocator owned pool.
    g_pool = apr_allocator_owner_get(svn_pool_create_allocator(FALSE));
    if (!g_pool) {
        fprintf(stderr, "SMOKE-FAIL [pool bootstrap]\n");
        return 72;
    }

    // svn_version_extended_t is opaque in C; only its accessors are public API.
    const svn_version_extended_t *extended = svn_version_extended(FALSE, g_pool);
    if (!extended) {
        fprintf(stderr, "SMOKE-FAIL [version info unavailable]\n");
        return 73;
    }
    printf("Subversion header: %d.%d.%d%s\n", SVN_VER_MAJOR, SVN_VER_MINOR, SVN_VER_MICRO, SVN_VER_TAG);
    printf("APR library      : %s\n", apr_version_string());
    printf("Build date/host  : %s %s / %s\n",
           svn_version_ext_build_date(extended),
           svn_version_ext_build_time(extended),
           svn_version_ext_build_host(extended));
    printf("Runtime host     : %s\n", svn_version_ext_runtime_osname(extended));
    fflush(stdout);

    svn_utf_initialize2(FALSE, g_pool); // void API on this pinned source
    CHECK("svn_ra_initialize", svn_ra_initialize(g_pool));
    printf("svn_ra_initialize  : ok\n");

    // Isolated empty configuration: never read the developer's ~/.subversion,
    // never contact a repository.
    apr_hash_t *cfg_hash = nullptr;
    CHECK("svn_config_get_config(empty)", svn_config_get_config(&cfg_hash, "svnflux-sdk-smoke-nonexistent-config-dir", g_pool));

    svn_client_ctx_t *context = nullptr;
    CHECK("svn_client_create_context2", svn_client_create_context2(&context, cfg_hash, g_pool));
    if (!context) {
        fprintf(stderr, "SMOKE-FAIL [client context is null]\n");
        return 74;
    }
    printf("svn_client_ctx_t   : created\n");

    // Teardown in reverse order of initialization.
    svn_pool_destroy(g_pool);
    g_pool = nullptr;
    apr_terminate();

    printf("SMOKE-PASS\n");
    fflush(stdout);
    exit_code = EXIT_SUCCESS;
    return exit_code;
}
