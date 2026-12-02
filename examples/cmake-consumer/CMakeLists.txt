cmake_minimum_required(VERSION 3.24)
project(SvnSdkConsumerExample LANGUAGES CXX)

# A real consumer: no .NET, no producer paths. The pinned SDK is restored into .deps/
# (or taken from a local ZIP override), then consumed via find_package.
list(APPEND CMAKE_MODULE_PATH "${CMAKE_CURRENT_SOURCE_DIR}")
include(svn-sdk.cmake)
svnflux_sdk_restore(LOCK "${CMAKE_CURRENT_SOURCE_DIR}/svn-sdk.lock.json")

if(NOT SvnFluxNative_ROOT)
    message(FATAL_ERROR "No SDK is pinned for this platform.")
endif()
find_package(SvnFluxNative CONFIG REQUIRED HINTS "${SvnFluxNative_ROOT}/lib/cmake/SvnFluxNative")

add_executable(checkout-info main.cpp)
target_compile_features(checkout-info PRIVATE cxx_std_17)
target_link_libraries(checkout-info PRIVATE SvnFluxNative::Client SvnFluxNative::Subr SvnFluxNative::Apr)
svnflux_native_deploy_runtime(TARGET checkout-info)
