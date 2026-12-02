# SvnFluxNativeTargets.cmake — imported targets for the SvnFluxNative SDK.
# Included by SvnFluxNativeConfig.cmake; requires SvnFluxNative_PACKAGE_PREFIX.
# Relocatable by construction: every path is derived from the package prefix at configure time.

if(NOT DEFINED SvnFluxNative_PACKAGE_PREFIX)
    message(FATAL_ERROR "SvnFluxNativeTargets.cmake must be included from SvnFluxNativeConfig.cmake.")
endif()

set(_svnflux_config_dir "${CMAKE_CURRENT_LIST_DIR}")

# Component list: target -> import library base name.
set(_SvnFluxNative_component_Apr "libapr-1")
set(_SvnFluxNative_component_AprUtil "libaprutil-1")
set(_SvnFluxNative_component_Subr "libsvn_subr-1")
set(_SvnFluxNative_component_Delta "libsvn_delta-1")
set(_SvnFluxNative_component_Diff "libsvn_diff-1")
set(_SvnFluxNative_component_Wc "libsvn_wc-1")
set(_SvnFluxNative_component_Ra "libsvn_ra-1")
set(_SvnFluxNative_component_Client "libsvn_client-1")
set(SvnFluxNative_supported_components Apr AprUtil Subr Delta Diff Wc Ra Client)

if(SvnFluxNative_FIND_COMPONENTS)
    set(_SvnFluxNative_requested ${SvnFluxNative_FIND_COMPONENTS})
else()
    set(_SvnFluxNative_requested ${SvnFluxNative_supported_components})
endif()

foreach(_component ${_SvnFluxNative_requested})
    if(NOT _component IN_LIST SvnFluxNative_supported_components)
        set(SvnFluxNative_${_component}_FOUND FALSE)
        if(SvnFluxNative_FIND_REQUIRED_${_component} OR SvnFluxNative_FIND_REQUIRED)
            set(SvnFluxNative_FOUND FALSE)
            set(SvnFluxNative_NOT_FOUND_MESSAGE "Component '${_component}' is not a public SvnFluxNative component (${SvnFluxNative_supported_components}).")
            return()
        endif()
        continue()
    endif()
    set(_import_base ${_SvnFluxNative_component_${_component}})
    set(_import_lib "${SvnFluxNative_PACKAGE_PREFIX}/lib/${_import_base}.lib")
    set(_runtime_dll "${SvnFluxNative_PACKAGE_PREFIX}/bin/${_import_base}.dll")
    if(NOT EXISTS "${_import_lib}" OR NOT EXISTS "${_runtime_dll}")
        set(SvnFluxNative_${_component}_FOUND FALSE)
        set(SvnFluxNative_FOUND FALSE)
        set(SvnFluxNative_NOT_FOUND_MESSAGE "Required file for component '${_component}' is missing from the SDK package.")
        return()
    endif()
    add_library(SvnFluxNative::${_component} SHARED IMPORTED)
    set_target_properties(SvnFluxNative::${_component} PROPERTIES IMPORTED_GLOBAL TRUE)
endforeach()

foreach(_component ${_SvnFluxNative_requested})
    set(_target SvnFluxNative::${_component})
    if(NOT TARGET ${_target})
        continue()
    endif()
    set(_import_base ${_SvnFluxNative_component_${_component}})
    set_target_properties(${_target} PROPERTIES
        IMPORTED_LOCATION_RELEASE "${SvnFluxNative_PACKAGE_PREFIX}/bin/${_import_base}.dll"
        IMPORTED_IMPLIB_RELEASE "${SvnFluxNative_PACKAGE_PREFIX}/lib/${_import_base}.lib"
        INTERFACE_INCLUDE_DIRECTORIES "$<BUILD_INTERFACE:${SvnFluxNative_INCLUDE_DIR}>;$<BUILD_INTERFACE:${SvnFluxNative_INCLUDE_DIR}/subversion-1>;$<BUILD_INTERFACE:${SvnFluxNative_INCLUDE_DIR}/apr-1>"
    )
    set(SvnFluxNative_${_component}_FOUND TRUE)
endforeach()

if(TARGET SvnFluxNative::AprUtil)
    set_property(TARGET SvnFluxNative::AprUtil APPEND PROPERTY INTERFACE_LINK_LIBRARIES SvnFluxNative::Apr)
endif()
if(TARGET SvnFluxNative::Delta)
    set_property(TARGET SvnFluxNative::Delta APPEND PROPERTY INTERFACE_LINK_LIBRARIES SvnFluxNative::Subr SvnFluxNative::Apr)
endif()
if(TARGET SvnFluxNative::Diff)
    set_property(TARGET SvnFluxNative::Diff APPEND PROPERTY INTERFACE_LINK_LIBRARIES SvnFluxNative::Subr SvnFluxNative::Apr)
endif()
if(TARGET SvnFluxNative::Wc)
    set_property(TARGET SvnFluxNative::Wc APPEND PROPERTY INTERFACE_LINK_LIBRARIES SvnFluxNative::Delta SvnFluxNative::Diff SvnFluxNative::Subr SvnFluxNative::AprUtil SvnFluxNative::Apr)
endif()
if(TARGET SvnFluxNative::Ra)
    set_property(TARGET SvnFluxNative::Ra APPEND PROPERTY INTERFACE_LINK_LIBRARIES SvnFluxNative::Delta SvnFluxNative::Subr SvnFluxNative::AprUtil SvnFluxNative::Apr)
endif()
if(TARGET SvnFluxNative::Client)
    set_property(TARGET SvnFluxNative::Client APPEND PROPERTY INTERFACE_LINK_LIBRARIES
        SvnFluxNative::Wc SvnFluxNative::Ra SvnFluxNative::Delta SvnFluxNative::Diff SvnFluxNative::Subr SvnFluxNative::AprUtil SvnFluxNative::Apr)
endif()

unset(_SvnFluxNative_requested)
