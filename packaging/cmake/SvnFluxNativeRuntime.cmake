# SvnFluxNativeRuntime.cmake — documented runtime deployment helper.
# Copies the explicit runtime file set from the SDK manifest next to the target's executable.
# It does not copy everything from bin/lib blindly and does not rely on scanning DLL imports.

function(svnflux_native_deploy_runtime)
    cmake_parse_arguments(PARSE_ARGV 0 SDR "" "TARGET;DESTINATION;SDK_ROOT" "")
    if(NOT SDR_TARGET)
        message(FATAL_ERROR "svnflux_native_deploy_runtime requires TARGET <name>.")
    endif()
    if(NOT TARGET ${SDR_TARGET})
        message(FATAL_ERROR "svnflux_native_deploy_runtime: '${SDR_TARGET}' is not a target.")
    endif()

    if(SDR_SDK_ROOT)
        set(_sdk_root "${SDR_SDK_ROOT}")
    else()
        set(_sdk_root "${SvnFluxNative_PACKAGE_PREFIX}")
    endif()

    set(_manifest "${_sdk_root}/manifest.json")
    if(NOT EXISTS "${_manifest}")
        message(FATAL_ERROR "svnflux_native_deploy_runtime: manifest not found at ${_manifest}; the runtime set is undeclared.")
    endif()

    file(READ "${_manifest}" _manifest_text)
    string(JSON _runtime_json ERROR_VARIABLE _error GET "${_manifest_text}" runtime files)
    if(_error)
        message(FATAL_ERROR "svnflux_native_deploy_runtime: manifest has no runtime.files: ${_error}")
    endif()
    string(JSON _count LENGTH "${_runtime_json}")

    set(_runtime_files "")
    math(EXPR _last "${_count} - 1")
    foreach(_index RANGE 0 ${_last})
        string(JSON _entry GET "${_runtime_json}" ${_index})
        string(JSON _path GET "${_entry}" relativePath)
        string(JSON _sha GET "${_entry}" sha256)
        list(APPEND _runtime_files "${_path}|${_sha}")
    endforeach()

    if(NOT SDR_DESTINATION)
        if(MSVC_IDE)
            # Visual Studio generators place the binary in a per-config directory at build time;
            # copying there at configure time would be wrong, so consumers of Ninja/Makefile builds
            # get the binary directory directly. For multi-config generators we deploy per-config.
            message(WARNING
                "svnflux_native_deploy_runtime: multi-config generator detected. Use "
                "set_target_properties(... PROPERTIES VS_DEPLOY...) or build-time deployment; "
                "this helper copies into the per-config target directory via POST_BUILD.")
        endif()
    endif()

    foreach(_entry ${_runtime_files})
        string(REGEX REPLACE "\\|[^|]+$" "" _path "${_entry}")
        string(REGEX REPLACE "^[^|]+\\|" "" _sha "${_entry}")
        set(_source "${_sdk_root}/${_path}")
        if(NOT EXISTS "${_source}")
            message(FATAL_ERROR "Runtime file '${_source}' declared in the manifest is missing from ${_sdk_root}.")
        endif()
        if(SDR_DESTINATION)
            set(_destination_dir "${SDR_DESTINATION}")
        else()
            set(_destination_dir "$<TARGET_FILE_DIR:${SDR_TARGET}>")
        endif()
        # Verify the hash of the source we are deploying so a mutated SDK fails loudly.
        file(SHA256 "${_source}" _actual)
        if(NOT _actual STREQUAL _sha)
            message(FATAL_ERROR "Runtime file '${_path}' hash mismatch (manifest ${_sha}, file ${_actual}).")
        endif()
        add_custom_command(TARGET ${SDR_TARGET} POST_BUILD
            COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${_source}" "${_destination_dir}/"
            COMMENT "Deploying SvnFluxNative runtime ${_path}")
    endforeach()

    unset(_runtime_files)
    unset(_manifest_text)
endfunction()
