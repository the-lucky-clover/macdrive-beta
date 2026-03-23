#pragma once

#include <windows.h>
#include <stdint.h>

// Define the calling convention for P/Invoke compatibility
#define MACFS_API extern "C" __declspec(dllexport)

// --- Structures for Data Transfer (Must match C# MacFsFileInfo) ---

// Use pragma pack to ensure the structure layout matches the C# [StructLayout(LayoutKind.Sequential)]
#pragma pack(push, 8) 
typedef struct {
    int64_t FileSize;
    int64_t AllocationSize;
    uint32_t FileAttributes;
    int64_t CreationTime; // Windows FILETIME (100-nanosecond intervals since Jan 1, 1601)
    int64_t LastAccessTime;
    int64_t LastWriteTime;
    wchar_t FileName[256]; // Must match the SizeConst=256 in C#
} MacFsFileInfo;
#pragma pack(pop)

// --- Function Signatures (Must match C# DllImport definitions) ---

// Error codes
#define MACFS_SUCCESS 0
#define MACFS_ERROR_NOT_FOUND 1
#define MACFS_ERROR_ACCESS_DENIED 2
#define MACFS_ERROR_IO 3

/**
 * @brief Initializes the driver and opens the physical disk handle.
 * @param diskPath Physical path to the disk (e.g., "\\.\PhysicalDrive1").
 * @param readOnly True for read-only access.
 * @return A handle (void*) to the opened volume, or NULL on failure.
 */
MACFS_API void* MacFs_OpenVolume(const wchar_t* diskPath, bool readOnly);

/**
 * @brief Closes the volume handle and cleans up resources.
 * @param volumeHandle Handle to the opened volume.
 */
MACFS_API void MacFs_CloseVolume(void* volumeHandle);

/**
 * @brief Reads data from the volume.
 * @param volumeHandle Handle to the opened volume.
 * @param fileHandle A handle to the opened file (managed internally by the driver).
 * @param buffer Buffer to receive the data.
 * @param offset Offset within the file to start reading.
 * @param length Number of bytes to read.
 * @param bytesRead Actual number of bytes read.
 * @return MACFS_SUCCESS on success, non-zero error code otherwise.
 */
MACFS_API int MacFs_ReadFile(
    void* volumeHandle, 
    void* fileHandle, 
    uint8_t* buffer, 
    int64_t offset, 
    int32_t length, 
    int32_t* bytesRead);

/**
 * @brief Writes data to the volume.
 * @param volumeHandle Handle to the opened volume.
 * @param fileHandle A handle to the opened file.
 * @param buffer Buffer containing the data to write.
 * @param offset Offset within the file to start writing.
 * @param length Number of bytes to write.
 * @param bytesWritten Actual number of bytes written.
 * @return MACFS_SUCCESS on success, non-zero error code otherwise.
 */
MACFS_API int MacFs_WriteFile(
    void* volumeHandle, 
    void* fileHandle, 
    const uint8_t* buffer, 
    int64_t offset, 
    int32_t length, 
    int32_t* bytesWritten);

/**
 * @brief Retrieves file metadata.
 * @param volumeHandle Handle to the opened volume.
 * @param path Path to the file/directory.
 * @param info Structure to be filled with file information.
 * @return MACFS_SUCCESS on success, non-zero error code otherwise.
 */
MACFS_API int MacFs_GetFileInfo(
    void* volumeHandle, 
    const wchar_t* path, 
    MacFsFileInfo* info);

/**
 * @brief Enumerates files in a directory.
 * @param volumeHandle Handle to the opened volume.
 * @param path Path to the directory.
 * @param callback A function pointer/delegate to receive file information for each entry.
 * @return MACFS_SUCCESS on success, non-zero error code otherwise.
 */
MACFS_API int MacFs_FindFiles(
    void* volumeHandle, 
    const wchar_t* path, 
    void* callback); // void* represents the function pointer/delegate type
