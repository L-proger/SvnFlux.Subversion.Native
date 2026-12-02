// Minimal consumer: initializes Subversion, reports its version through the SDK API,
// creates a client context with isolated config. Replace the body with real work; the
// public headers under include/subversion-1 are the same the libraries were built from.
#include <stdio.h>
#include <stdlib.h>

#include <apr.h>
#include <apr_pools.h>
#include <svn_cmdline.h>
#include <svn_config.h>
#include <svn_client.h>
#include <svn_error.h>
#include <svn_pools.h>
#include <svn_version.h>

int main(int argc, char** argv) {
    if (svn_cmdline_init("svn-sdk-example", stderr) != EXIT_SUCCESS) {
        return 71;
    }
    apr_pool_t* pool = apr_allocator_owner_get(svn_pool_create_allocator(FALSE));

    const svn_version_t* version = svn_subr_version();
    printf("Subversion %d.%d.%d%s\n", version->major, version->minor,
           version->patch, version->tag ? version->tag : "");

    apr_hash_t* cfg = nullptr;
    if (svn_config_get_config(&cfg, nullptr, pool)) {
        fprintf(stderr, "config init failed\n");
        return 1;
    }
    svn_client_ctx_t* ctx = nullptr;
    if (svn_client_create_context2(&ctx, cfg, pool)) {
        fprintf(stderr, "client context failed\n");
        return 1;
    }
    printf("client context ready; pass a working copy path to extend this example\n");

    svn_pool_destroy(pool);
    apr_terminate();
    return EXIT_SUCCESS;
}
