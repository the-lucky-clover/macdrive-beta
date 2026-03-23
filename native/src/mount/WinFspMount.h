/**
 * WinFspMount.h - WinFsp file system integration for mounting Mac volumes
 */

#pragma once

#define WIN32_NO_STATUS
#include <windows.h>
#undef WIN32_NO_STATUS

#ifdef WINFSP_ENABLED
#include <winfsp/winfsp.h>
#endif

#include <string>
#include <memory>
#include <functional>
#include "../fs/FileSystemDriver.h"

// Alias for file system namespace
namespace FS = MacDisk::FS;

namespace MacDisk::Mount {

// Forward declarations
struct MountContext;

class WinFspMount {
public:
    WinFspMount();
    ~WinFspMount();
    
    // Check if WinFsp is installed
    static bool IsWinFspInstalled();
    static std::wstring GetWinFspDllPath();
    
    // Mount a Mac volume
    bool Mount(
        std::shared_ptr<FS::IFileSystemDriver> driver,
        wchar_t driveLetter,
        const std::wstring& volumeLabel,
        bool readOnly = false
    );
    
    // Unmount
    bool Unmount();
    
    // Status
    bool IsMounted() const { return m_mounted; }
    wchar_t GetDriveLetter() const { return m_driveLetter; }
    std::wstring GetMountPoint() const;
    
    // Error handling
    std::wstring GetLastError() const { return m_lastError; }

private:
    bool m_mounted;
    wchar_t m_driveLetter;
    std::wstring m_lastError;
    std::unique_ptr<MountContext> m_context;
    
#ifdef WINFSP_ENABLED
    FSP_FILE_SYSTEM* m_fileSystem;
    
    // WinFsp callbacks
    static NTSTATUS GetVolumeInfo(FSP_FILE_SYSTEM* FileSystem, FSP_FSCTL_VOLUME_INFO* VolumeInfo);
    static NTSTATUS GetSecurityByName(FSP_FILE_SYSTEM* FileSystem,
        PWSTR FileName, PUINT32 PFileAttributes,
        PSECURITY_DESCRIPTOR SecurityDescriptor, SIZE_T* PSecurityDescriptorSize);
    static NTSTATUS Create(FSP_FILE_SYSTEM* FileSystem,
        PWSTR FileName, UINT32 CreateOptions, UINT32 GrantedAccess,
        UINT32 FileAttributes, PSECURITY_DESCRIPTOR SecurityDescriptor, UINT64 AllocationSize,
        PVOID* PFileContext, FSP_FSCTL_FILE_INFO* FileInfo);
    static NTSTATUS Open(FSP_FILE_SYSTEM* FileSystem,
        PWSTR FileName, UINT32 CreateOptions, UINT32 GrantedAccess,
        PVOID* PFileContext, FSP_FSCTL_FILE_INFO* FileInfo);
    static NTSTATUS Close(FSP_FILE_SYSTEM* FileSystem, PVOID FileContext);
    static NTSTATUS Read(FSP_FILE_SYSTEM* FileSystem,
        PVOID FileContext, PVOID Buffer, UINT64 Offset, ULONG Length,
        PULONG PBytesTransferred);
    static NTSTATUS Write(FSP_FILE_SYSTEM* FileSystem,
        PVOID FileContext, PVOID Buffer, UINT64 Offset, ULONG Length,
        BOOLEAN WriteToEndOfFile, BOOLEAN ConstrainedIo,
        PULONG PBytesTransferred, FSP_FSCTL_FILE_INFO* FileInfo);
    static NTSTATUS ReadDirectory(FSP_FILE_SYSTEM* FileSystem,
        PVOID FileContext, PWSTR Pattern, PWSTR Marker,
        PVOID Buffer, ULONG Length, PULONG PBytesTransferred);
    static NTSTATUS GetFileInfo(FSP_FILE_SYSTEM* FileSystem,
        PVOID FileContext, FSP_FSCTL_FILE_INFO* FileInfo);
#else
    void* m_fileSystem;
#endif
};

// Mount context shared between callbacks
struct MountContext {
    std::shared_ptr<FS::IFileSystemDriver> driver;
    std::wstring volumeLabel;
    bool readOnly;
    uint64_t totalSize;
    uint64_t freeSize;
};

// File context for open files
struct FileContext {
    std::wstring path;
    bool isDirectory;
    uint64_t fileSize;
    FILETIME creationTime;
    FILETIME lastAccessTime;
    FILETIME lastWriteTime;
    uint32_t fileAttributes;
};

} // namespace MacDisk::Mount
