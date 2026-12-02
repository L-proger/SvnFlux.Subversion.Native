cmake_minimum_required(VERSION 3.24)
project(SvnFluxNativeSdkSmoke LANGUAGES CXX)

# The SDK root is passed in from the outside (Verify-Sdk.ps1 unpacks the final ZIP
# into a fresh temporary path and points this project at it). This project never
# references the producer's .build tree, private headers, TortoiseSVN or system OpenSSL.
if(NOT DEFINED SVN_SDK_ROOT)
    message(FATAL_ERROR "Define SVN_SDK_ROOT to an unpacked SDK directory.")
endif()

if(NOT EXISTS "${SVN_SDK_ROOT}/manifest.json")
    message(FATAL_ERROR "SVN_SDK_ROOT '${SVN_SDK_ROOT}' has no manifest.json.")
endif()

add_executable(svncore main.cpp)
target_compile_features(svncore PRIVATE cxx_std_17)
if(MSVC)
    target_compile_options(svncore PRIVATE /W4 /utf-8)
endif()

find_package(SvnFluxNative CONFIG REQUIRED
    PATHS "${SVN_SDK_ROOT}/lib/cmake/SvnFluxNative" NO_DEFAULT_PATH)

target_link_libraries(svncore PRIVATE
    SvnFluxNative::Client
    SvnFluxNative::Ra
    SvnFluxNative::Subr
    SvnFluxNative::Apr
)

svnflux_native_deploy_runtime(TARGET svncore)
