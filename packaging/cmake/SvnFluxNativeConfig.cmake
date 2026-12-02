# SvnFluxNativeConfig.cmake — relocatable package entry point.
# Performs NO network operations: SDK restore happens before find_package.

# Package prefix is derived from this file's own location: never a build-machine path.
get_filename_component(SvnFluxNative_PACKAGE_PREFIX "${CMAKE_CURRENT_LIST_DIR}/../../.." ABSOLUTE)

set(SvnFluxNative_SCHEMA_VERSION 1)

set(_svnflux_manifest "${SvnFluxNative_PACKAGE_PREFIX}/manifest.json")
if(NOT EXISTS "${_svnflux_manifest}")
    set(SvnFluxNative_FOUND FALSE)
    set(SvnFluxNative_NOT_FOUND_MESSAGE "SDK manifest.json is missing next to the package; the SDK tree is damaged.")
    return()
endif()

# Read the small leading portion of the manifest for version/provenance fields.
file(READ "${_svnflux_manifest}" _svnflux_manifest_text)
string(JSON _svnflux_schema ERROR_VARIABLE _error GET "${_svnflux_manifest_text}" schemaVersion)
if(_error)
    set(SvnFluxNative_FOUND FALSE)
    set(SvnFluxNative_NOT_FOUND_MESSAGE "manifest.json is not valid JSON: ${_error}")
    return()
endif()
if(NOT _svnflux_schema EQUAL SvnFluxNative_SCHEMA_VERSION)
    set(SvnFluxNative_FOUND FALSE)
    set(SvnFluxNative_NOT_FOUND_MESSAGE "manifest schema ${_svnflux_schema} is not supported by this package reader (${SvnFluxNative_SCHEMA_VERSION}).")
    return()
endif()

string(JSON SvnFluxNative_SDK_VERSION GET "${_svnflux_manifest_text}" sdkVersion)
string(JSON SvnFluxNative_ARTIFACT_ID GET "${_svnflux_manifest_text}" artifactId)
string(JSON SvnFluxNative_SVN_VERSION GET "${_svnflux_manifest_text}" subversion version)
string(JSON SvnFluxNative_SVN_COMMIT GET "${_svnflux_manifest_text}" subversion commit)
string(JSON _svnflux_os GET "${_svnflux_manifest_text}" target os)
string(JSON _svnflux_arch GET "${_svnflux_manifest_text}" target architecture)
string(JSON _svnflux_abi GET "${_svnflux_manifest_text}" target abi)
string(JSON _svnflux_crt GET "${_svnflux_manifest_text}" build crt)
string(JSON _svnflux_toolset GET "${_svnflux_manifest_text}" build toolset)

# A consumer may pin the exact SDK identity it expects; mismatch is a hard error.
if(DEFINED SvnFluxNative_EXPECTED_SDK_VERSION AND NOT SvnFluxNative_EXPECTED_SDK_VERSION STREQUAL SvnFluxNative_SDK_VERSION)
    set(SvnFluxNative_FOUND FALSE)
    set(SvnFluxNative_NOT_FOUND_MESSAGE
        "Expected SvnFluxNative SDK version '${SvnFluxNative_EXPECTED_SDK_VERSION}', found '${SvnFluxNative_SDK_VERSION}' (${SvnFluxNative_ARTIFACT_ID}).")
    return()
endif()

# The artifact must match the build we are configuring for, not merely the host we are running on.
if(NOT _svnflux_os STREQUAL "windows")
    set(SvnFluxNative_FOUND FALSE)
    set(SvnFluxNative_NOT_FOUND_MESSAGE "This SDK artifact targets os '${_svnflux_os}' and cannot be used for this build.")
    return()
endif()
if(WIN32)
    # MSVC with Ninja can report the host CPU as CMAKE_SYSTEM_PROCESSOR
    # when vcvars selects a cross-compiler. Prefer the compiler's target.
    set(_svnflux_target "${CMAKE_CXX_COMPILER_ARCHITECTURE_ID}")
    if(NOT _svnflux_target)
        set(_svnflux_target "${CMAKE_C_COMPILER_ARCHITECTURE_ID}")
    endif()
    if(NOT _svnflux_target)
        set(_svnflux_target "${CMAKE_VS_PLATFORM_NAME}")
    endif()
    if(NOT _svnflux_target)
        set(_svnflux_target "${CMAKE_GENERATOR_PLATFORM}")
    endif()
    if(NOT _svnflux_target)
        set(_svnflux_target "${CMAKE_SYSTEM_PROCESSOR}")
    endif()
    string(TOLOWER "${_svnflux_target}" _svnflux_want_arch)
    if(NOT CMAKE_SIZEOF_VOID_P EQUAL 8)
        set(_svnflux_want_arch "unsupported")
    elseif(_svnflux_want_arch MATCHES "^(arm64|aarch64)$")
        set(_svnflux_want_arch "aarch64")
    elseif(_svnflux_want_arch MATCHES "^(x64|amd64|x86_64)$")
        set(_svnflux_want_arch "x86_64")
    endif()
    if(NOT _svnflux_arch STREQUAL _svnflux_want_arch)
        set(SvnFluxNative_FOUND FALSE)
        set(SvnFluxNative_NOT_FOUND_MESSAGE
            "SDK artifact '${SvnFluxNative_ARTIFACT_ID}' targets '${_svnflux_arch}' but this build targets '${_svnflux_want_arch}'.")
        return()
    endif()
endif()

# Supported toolchain profiles are declared, never inferred.
if(NOT _svnflux_abi STREQUAL "msvc" OR NOT _svnflux_toolset STREQUAL "msvc143")
    set(SvnFluxNative_FOUND FALSE)
    set(SvnFluxNative_NOT_FOUND_MESSAGE
        "SDK ABI '${_svnflux_abi}' with toolset '${_svnflux_toolset}' is not a verified profile for this reader.")
    return()
endif()
if(MSVC AND NOT MSVC_VERSION MATCHES "^1[4-9][0-9][0-9]$")
    set(SvnFluxNative_FOUND FALSE)
    set(SvnFluxNative_NOT_FOUND_MESSAGE
        "MSVC_VERSION ${MSVC_VERSION} is outside the verified msvc143 profile (Visual Studio 2022 toolset family).")
    return()
endif()
if(MSVC AND NOT _svnflux_crt STREQUAL "MD")
    # The consumer's own choice is validated in the targets file against the imported CRT.
endif()

set(SvnFluxNative_VERSION "${SvnFluxNative_SDK_VERSION}")
set(SvnFluxNative_INCLUDE_DIR "${SvnFluxNative_PACKAGE_PREFIX}/include")
set(SvnFluxNative_BIN_DIR "${SvnFluxNative_PACKAGE_PREFIX}/bin")
set(SvnFluxNative_LIB_DIR "${SvnFluxNative_PACKAGE_PREFIX}/lib")

include("${CMAKE_CURRENT_LIST_DIR}/SvnFluxNativeTargets.cmake")
include("${CMAKE_CURRENT_LIST_DIR}/SvnFluxNativeRuntime.cmake")

set(SvnFluxNative_FOUND TRUE)
unset(_svnflux_manifest_text)
unset(_svnflux_manifest)
