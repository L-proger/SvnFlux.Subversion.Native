# svn-sdk.cmake — tiny dependency-restorer for consumers (no .NET required).
# Reads svn-sdk.lock.json, downloads the pinned SDK ZIP once into .deps/, verifies SHA-256,
# and exposes SvnFluxNative_ROOT. Subsequent configure runs work offline from .deps/.
#
# Local override for testing an unpublished SDK (before the Release exists):
#   cmake -DSVN_SDK_LOCAL_ZIP=C:/path/to/SvnFluxNative-<ver>-<artifact>.zip ...
function(svnflux_sdk_restore)
    cmake_parse_arguments(RESTORE "" "LOCK;DEPS_DIR" "" ${ARGN})
    if(NOT RESTORE_LOCK)
        message(FATAL_ERROR "svnflux_sdk_restore: LOCK is required")
    endif()
    if(NOT RESTORE_DEPS_DIR)
        set(RESTORE_DEPS_DIR "${CMAKE_SOURCE_DIR}/.deps")
    endif()

    file(READ "${RESTORE_LOCK}" _lock_text)
    string(JSON _lock_schema ERROR_VARIABLE _e GET "${_lock_text}" schemaVersion)
    if(_e OR NOT _lock_schema EQUAL 1)
        message(FATAL_ERROR "svn-sdk.lock.json: unsupported schema: ${_e}")
    endif()
    string(JSON _repo GET "${_lock_text}" releaseRepository)
    string(JSON _count LENGTH "${_lock_text}" artifacts)

    # The SDK entry for this platform. Keep this mapping explicit: no silent latest-version choice.
    set(_arch_id "${CMAKE_C_COMPILER_ARCHITECTURE_ID}")
    if(NOT _arch_id)
        set(_arch_id "${CMAKE_VS_PLATFORM_NAME}")
    endif()
    if(NOT _arch_id AND CMAKE_GENERATOR_PLATFORM)
        set(_arch_id "${CMAKE_GENERATOR_PLATFORM}")
    endif()
    set(_wanted "")
    if(WIN32 AND CMAKE_SIZEOF_VOID_P EQUAL 8)
        if(_arch_id MATCHES "^[xX]64$|^AMD64$|^x86_64$" OR (_arch_id STREQUAL "" AND MSVC))
            # Ninja with an empty arch id can only come from a host x64 cl.exe session;
            # ARM64 sessions set ARM64 there. Accept only when MSVC is the compiler.
            if(MSVC)
                set(_wanted "win-x64-msvc143-release-md")
            endif()
        endif()
    endif()

    # One artifact per lock file in this first release: read entry 0 directly
    # (per-index JSON access is not portable across CMake versions).
    string(JSON _entry ERROR_VARIABLE _entry_err GET "${_lock_text}" artifacts 0)
    if(_entry_err)
        message(FATAL_ERROR "svnflux_sdk_restore: cannot read artifacts[0]: ${_entry_err}")
    endif()
    string(JSON _id GET "${_entry}" artifactId)
    if(NOT _id STREQUAL _wanted)
        set(_entry -1)
    endif()
    if(_entry LESS 0)
        set(SvnFluxNative_ROOT "" PARENT_SCOPE)
        message(WARNING "svnflux_sdk_restore: no pinned SDK for '${_wanted}' (platform unsupported by the lock file).")
        return()
    endif()

    string(JSON _file GET "${_entry}" fileName)
    string(JSON _url GET "${_entry}" url)
    string(JSON _sha GET "${_entry}" sha256)
    string(JSON _sdk_version GET "${_lock_text}" sdkVersion)

    set(_archive "${RESTORE_DEPS_DIR}/${_file}")
    if(SVN_SDK_LOCAL_ZIP)
        # Local override: use the given ZIP and record it under the locked name.
        file(MAKE_DIRECTORY "${RESTORE_DEPS_DIR}")
        configure_file("${SVN_SDK_LOCAL_ZIP}" "${_archive}" COPYONLY)
        message(STATUS "svnflux_sdk_restore: local override ${SVN_SDK_LOCAL_ZIP}")
    elseif(EXISTS "${_archive}")
        message(STATUS "svnflux_sdk_restore: using cached ${_file}")
    else()
        if(_sha MATCHES "^REPLACE|^$")
            message(FATAL_ERROR "svnflux_sdk_restore: the lock entry has no published checksum yet. Point -DSVN_SDK_LOCAL_ZIP at a locally built SDK ZIP, or update the lock after the first publication.")
        endif()
        file(DOWNLOAD "${_url}" "${_archive}" STATUS _status TLS_VERIFY ON)
        list(GET _status 0 _code)
        if(NOT _code EQUAL 0)
            file(REMOVE "${_archive}")
            message(FATAL_ERROR "svnflux_sdk_restore: download failed: ${_status}")
        endif()
    endif()

    file(SHA256 "${_archive}" _actual)
    if(NOT _actual STREQUAL _sha)
        file(REMOVE "${_archive}")
        message(FATAL_ERROR "svnflux_sdk_restore: SHA-256 mismatch for ${_file} (locked ${_sha}, got ${_actual}). The archive was removed; nothing was extracted.")
    endif()

    set(_unpacked "${RESTORE_DEPS_DIR}/unpacked/${_file}/")
    if(NOT EXISTS "${_unpacked}/manifest.json")
        file(MAKE_DIRECTORY "${_unpacked}")
        execute_process(COMMAND "${CMAKE_COMMAND}" -E tar xf "${_archive}" WORKING_DIRECTORY "${_unpacked}" RESULT_VARIABLE _x)
        if(NOT _x EQUAL 0)
            message(FATAL_ERROR "svnflux_sdk_restore: extraction failed")
        endif()
    endif()

    set(SvnFluxNative_ROOT "${_unpacked}" PARENT_SCOPE)
    set(SvnFluxNative_SDK_VERSION "${_sdk_version}" PARENT_SCOPE)
    set(SvnFluxNative_RELEASE_REPOSITORY "${_repo}" PARENT_SCOPE)
endfunction()
