cmake_minimum_required(VERSION 3.20)
project(MacDisk VERSION 2.0.77 LANGUAGES CXX C)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# Windows-specific settings
if(WIN32)
    add_definitions(-DUNICODE -D_UNICODE -DWIN32_LEAN_AND_MEAN)
    set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
endif()

# WinFsp paths
set(WINFSP_PATH "C:/Program Files (x86)/WinFsp" CACHE PATH "WinFsp installation path")
set(WINFSP_INC "${WINFSP_PATH}/inc")
set(WINFSP_LIB "${WINFSP_PATH}/lib")

# Check for WinFsp
if(EXISTS "${WINFSP_INC}/winfsp/winfsp.h")
    message(STATUS "Found WinFsp at ${WINFSP_PATH}")
    set(WINFSP_FOUND TRUE)
else()
    message(WARNING "WinFsp not found at ${WINFSP_PATH} - mounting will be disabled")
    set(WINFSP_FOUND FALSE)
endif()

# Main executable
add_executable(MacDisk WIN32
    src/main.cpp
    src/gui/MainWindow.cpp
    src/gui/MainWindow.h
    src/gui/Theme.cpp
    src/gui/Theme.h
    src/gui/Animation.cpp
    src/gui/Animation.h
    src/disk/DiskManager.cpp
    src/disk/DiskManager.h
    src/disk/RawDisk.cpp
    src/disk/RawDisk.h
    src/fs/ApfsDriver.cpp
    src/fs/ApfsDriver.h
    src/fs/HfsDriver.cpp
    src/fs/HfsDriver.h
    src/fs/FileSystemDriver.h
    src/mount/WinFspMount.cpp
    src/mount/WinFspMount.h
    MacDisk.rc
)

target_include_directories(MacDisk PRIVATE 
    ${CMAKE_CURRENT_SOURCE_DIR}/src
)

# Link Windows libraries
target_link_libraries(MacDisk PRIVATE
    dwmapi
    uxtheme
    comctl32
    gdi32
    user32
    shell32
    ole32
    advapi32
)

# WinFsp integration
if(WINFSP_FOUND)
    target_include_directories(MacDisk PRIVATE ${WINFSP_INC})
    target_link_directories(MacDisk PRIVATE ${WINFSP_LIB})
    target_link_libraries(MacDisk PRIVATE winfsp-x64)
    target_compile_definitions(MacDisk PRIVATE WINFSP_ENABLED=1)
endif()

# Copy to output
add_custom_command(TARGET MacDisk POST_BUILD
    COMMAND ${CMAKE_COMMAND} -E copy_if_different
        $<TARGET_FILE:MacDisk>
        ${CMAKE_SOURCE_DIR}/bin/$<TARGET_FILE_NAME:MacDisk>
)
