cmake_minimum_required(VERSION 3.16)
project(vxexr C CXX)

# TINYEXR_DIR: the tinyexr sources fetched by fetch_tinyexr.py (tinyexr.h, exr_reader.hh,
# streamreader.hh, deps/miniz/miniz.c and miniz.h).
if(NOT TINYEXR_DIR)
  message(FATAL_ERROR "Set TINYEXR_DIR to the fetched tinyexr sources.")
endif()
# A Windows path from the runner (D:\a\_temp) would be read as escapes.
file(TO_CMAKE_PATH "${TINYEXR_DIR}" TINYEXR_DIR)

set(CMAKE_CXX_STANDARD 11)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
set(CMAKE_C_VISIBILITY_PRESET hidden)
set(CMAKE_CXX_VISIBILITY_PRESET hidden)

add_library(vxexr SHARED vxexr.cc ${TINYEXR_DIR}/deps/miniz/miniz.c)
target_include_directories(vxexr PRIVATE ${TINYEXR_DIR} ${TINYEXR_DIR}/deps/miniz)
if(MSVC)
  target_compile_definitions(vxexr PRIVATE _CRT_SECURE_NO_WARNINGS)
endif()
