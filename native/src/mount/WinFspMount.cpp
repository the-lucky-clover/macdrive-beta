/**
 * WinFspMount.cpp - WinFsp file system implementation
 */

#include "WinFspMount.h"
#include <shlwapi.h>
#include <vector>
#include <chrono>

#pragma comment(lib, "shlwapi.lib")

namespace MacDisk::Mount {

#ifdef WINFSP_ENABLED
// Initialize WinFsp interface
static FSP_FILE_SYSTEM_INTERFACE g_FileSystemInterface = {
    WinFspMount::GetVolumeInfo,
    nullptr, // SetVolumeLabel
    WinFspMount::GetSecurityByName,
    WinFspMount::Create,
    WinFspMount::Open,
    nullptr, // Overwrite
    nullptr, // Cleanup
    WinFspMount::Close,
    WinFspMount::Read,
    WinFspMount::Write,
    nullptr, // Flush
    WinFspMount::GetFileInfo,
    nullptr, // SetBasicInfo
    nullptr, // SetFileSize
    nullptr, // CanDelete
    nullptr, // Rename
    nullptr, // GetSecurity
    nullptr, // SetSecurity
    WinFspMount::ReadDirectory,
};
#endif

WinFspMount::WinFspMount()
    : m_mounted(false)
    , m_driveLetter(0)
    , m_fileSystem(nullptr)
{
}

WinFspMount::~WinFspMount() {
    Unmount();
}

bool WinFspMount::IsWinFspInstalled() {
    std::wstring dllPath = GetWinFspDllPath();
    if (dllPath.empty()) {
        return false;
    }
    
    HMODULE hModule = LoadLibraryW(dllPath.c_str());
    if (hModule) {
        FreeLibrary(hModule);
        return true;
    }
    return false;
}

std::wstring WinFspMount::GetWinFspDllPath() {
    // Check registry for installation path
    HKEY hKey;
    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, 
                      L"SOFTWARE\\WinFsp", 
                      0, KEY_READ | KEY_WOW64_64KEY, &hKey) == ERROR_SUCCESS) {
        wchar_t installDir[MAX_PATH];
        DWORD size = sizeof(installDir);
        if (RegQueryValueExW(hKey, L"InstallDir", nullptr, nullptr, 
                            (LPBYTE)installDir, &size) == ERROR_SUCCESS) {
            RegCloseKey(hKey);
            std::wstring path = installDir;
            path += L"\\bin\\winfsp-x64.dll";
            if (PathFileExistsW(path.c_str())) {
                return path;
            }
        }
        RegCloseKey(hKey);
    }
    
    // Try common installation paths
    const wchar_t* commonPaths[] = {
        L"C:\\Program Files (x86)\\WinFsp\\bin\\winfsp-x64.dll",
        L"C:\\Program Files\\WinFsp\\bin\\winfsp-x64.dll",
    };
    
    for (const auto& path : commonPaths) {
        if (PathFileExistsW(path)) {
            return path;
        }
    }
    
    return L"";
}

bool WinFspMount::Mount(
    std::shared_ptr<FS::IFileSystemDriver> driver,
    wchar_t driveLetter,
    const std::wstring& volumeLabel,
    bool readOnly)
{
#ifdef WINFSP_ENABLED
    if (m_mounted) {
        m_lastError = L"Already mounted";
        return false;
    }
    
    if (!IsWinFspInstalled()) {
        m_lastError = L"WinFsp is not installed. Please download from https://winfsp.dev/";
        return false;
    }
    
    // Create mount context
    m_context = std::make_unique<MountContext>();
    m_context->driver = driver;
    m_context->volumeLabel = volumeLabel;
    m_context->readOnly = readOnly;
    m_context->totalSize = driver->GetTotalBytes();
    m_context->freeSize = driver->GetFreeBytes();
    
    // Volume parameters
    FSP_FSCTL_VOLUME_PARAMS volumeParams = {};
    volumeParams.SectorSize = 512;
    volumeParams.SectorsPerAllocationUnit = 1;
    volumeParams.VolumeCreationTime = 0;
    volumeParams.VolumeSerialNumber = 0;
    volumeParams.FileInfoTimeout = 1000;
    volumeParams.CaseSensitiveSearch = 1;
    volumeParams.CasePreservedNames = 1;
    volumeParams.UnicodeOnDisk = 1;
    volumeParams.PersistentAcls = 0;
    volumeParams.ReadOnlyVolume = readOnly ? 1 : 0;
    wcscpy_s(volumeParams.Prefix, L"");
    wcscpy_s(volumeParams.FileSystemName, L"MacDisk");
    
    // Create file system
    NTSTATUS status = FspFileSystemCreate(
        const_cast<PWSTR>(L"WinFsp.Disk"),
        &volumeParams,
        &g_FileSystemInterface,
        &m_fileSystem
    );
    
    if (!NT_SUCCESS(status)) {
        m_lastError = L"Failed to create file system: " + std::to_wstring(status);
        return false;
    }
    
    // Set user context
    FspFileSystemSetMountPoint(m_fileSystem, nullptr);
    m_fileSystem->UserContext = m_context.get();
    
    // Set mount point to drive letter
    wchar_t mountPoint[4] = { driveLetter, L':', L'\\', 0 };
    status = FspFileSystemSetMountPoint(m_fileSystem, mountPoint);
    
    if (!NT_SUCCESS(status)) {
        FspFileSystemDelete(m_fileSystem);
        m_fileSystem = nullptr;
        m_lastError = L"Failed to set mount point: " + std::to_wstring(status);
        return false;
    }
    
    // Start the file system dispatcher
    status = FspFileSystemStartDispatcher(m_fileSystem, 0);
    
    if (!NT_SUCCESS(status)) {
        FspFileSystemDelete(m_fileSystem);
        m_fileSystem = nullptr;
        m_lastError = L"Failed to start dispatcher: " + std::to_wstring(status);
        return false;
    }
    
    m_mounted = true;
    m_driveLetter = driveLetter;
    
    return true;
#else
    m_lastError = L"WinFsp support not compiled in";
    return false;
#endif
}

bool WinFspMount::Unmount() {
#ifdef WINFSP_ENABLED
    if (!m_mounted || !m_fileSystem) {
        return false;
    }
    
    FspFileSystemStopDispatcher(m_fileSystem);
    FspFileSystemDelete(m_fileSystem);
    m_fileSystem = nullptr;
    m_context.reset();
    m_mounted = false;
    m_driveLetter = 0;
    
    return true;
#else
    return false;
#endif
}

std::wstring WinFspMount::GetMountPoint() const {
    if (!m_mounted) {
        return L"";
    }
    return std::wstring(1, m_driveLetter) + L":\\";
}

#ifdef WINFSP_ENABLED
// WinFsp Callbacks

NTSTATUS WinFspMount::GetVolumeInfo(FSP_FILE_SYSTEM* FileSystem, FSP_FSCTL_VOLUME_INFO* VolumeInfo) {
    MountContext* ctx = static_cast<MountContext*>(FileSystem->UserContext);
    
    VolumeInfo->TotalSize = ctx->totalSize;
    VolumeInfo->FreeSize = ctx->freeSize;
    
    size_t labelLen = ctx->volumeLabel.length();
    if (labelLen > 31) labelLen = 31;
    memcpy(VolumeInfo->VolumeLabel, ctx->volumeLabel.c_str(), labelLen * sizeof(wchar_t));
    VolumeInfo->VolumeLabelLength = static_cast<UINT16>(labelLen * sizeof(wchar_t));
    
    return STATUS_SUCCESS;
}

NTSTATUS WinFspMount::GetSecurityByName(FSP_FILE_SYSTEM* FileSystem,
    PWSTR FileName, PUINT32 PFileAttributes,
    PSECURITY_DESCRIPTOR SecurityDescriptor, SIZE_T* PSecurityDescriptorSize)
{
    MountContext* ctx = static_cast<MountContext*>(FileSystem->UserContext);
    
    // Get file info from driver
    FS::FileEntry entry;
    if (!ctx->driver->GetFileInfo(FileName, entry)) {
        return STATUS_OBJECT_NAME_NOT_FOUND;
    }
    
    if (PFileAttributes) {
        *PFileAttributes = entry.isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
    }
    
    // Return empty security descriptor for now
    if (PSecurityDescriptorSize) {
        *PSecurityDescriptorSize = 0;
    }
    
    return STATUS_SUCCESS;
}

NTSTATUS WinFspMount::Create(FSP_FILE_SYSTEM* FileSystem,
    PWSTR FileName, UINT32 CreateOptions, UINT32 GrantedAccess,
    UINT32 FileAttributes, PSECURITY_DESCRIPTOR SecurityDescriptor, UINT64 AllocationSize,
    PVOID* PFileContext, FSP_FSCTL_FILE_INFO* FileInfo)
{
    MountContext* ctx = static_cast<MountContext*>(FileSystem->UserContext);
    
    if (ctx->readOnly) {
        return STATUS_MEDIA_WRITE_PROTECTED;
    }
    
    // For now, don't support creating new files
    return STATUS_NOT_IMPLEMENTED;
}

NTSTATUS WinFspMount::Open(FSP_FILE_SYSTEM* FileSystem,
    PWSTR FileName, UINT32 CreateOptions, UINT32 GrantedAccess,
    PVOID* PFileContext, FSP_FSCTL_FILE_INFO* FileInfo)
{
    MountContext* ctx = static_cast<MountContext*>(FileSystem->UserContext);
    
    FS::FileEntry entry;
    if (!ctx->driver->GetFileInfo(FileName, entry)) {
        return STATUS_OBJECT_NAME_NOT_FOUND;
    }
    
    // Create file context
    FileContext* fileCtx = new FileContext();
    fileCtx->path = FileName;
    fileCtx->isDirectory = entry.isDirectory;
    fileCtx->fileSize = entry.size;
    fileCtx->fileAttributes = entry.isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
    
    // Convert times from chrono to FILETIME
    auto toFileTime = [](std::chrono::system_clock::time_point tp) -> FILETIME {
        auto duration = tp.time_since_epoch();
        auto micros = std::chrono::duration_cast<std::chrono::microseconds>(duration).count();
        // FILETIME is 100ns intervals since 1601, time_point is since 1970
        ULONGLONG ft = (micros * 10ULL) + 116444736000000000ULL;
        FILETIME result;
        result.dwLowDateTime = static_cast<DWORD>(ft);
        result.dwHighDateTime = static_cast<DWORD>(ft >> 32);
        return result;
    };
    
    fileCtx->creationTime = toFileTime(entry.createdTime);
    fileCtx->lastAccessTime = toFileTime(entry.modifiedTime);
    fileCtx->lastWriteTime = toFileTime(entry.modifiedTime);
    
    *PFileContext = fileCtx;
    
    // Fill FileInfo
    FileInfo->FileAttributes = fileCtx->fileAttributes;
    FileInfo->ReparseTag = 0;
    FileInfo->AllocationSize = (fileCtx->fileSize + 4095) & ~4095ULL;
    FileInfo->FileSize = fileCtx->fileSize;
    FileInfo->CreationTime = *(PUINT64)&fileCtx->creationTime;
    FileInfo->LastAccessTime = *(PUINT64)&fileCtx->lastAccessTime;
    FileInfo->LastWriteTime = *(PUINT64)&fileCtx->lastWriteTime;
    FileInfo->ChangeTime = FileInfo->LastWriteTime;
    FileInfo->IndexNumber = 0;
    FileInfo->HardLinks = 0;
    
    return STATUS_SUCCESS;
}

NTSTATUS WinFspMount::Close(FSP_FILE_SYSTEM* FileSystem, PVOID FileContext) {
    FileContext* fileCtx = static_cast<FileContext*>(FileContext);
    delete fileCtx;
    return STATUS_SUCCESS;
}

NTSTATUS WinFspMount::Read(FSP_FILE_SYSTEM* FileSystem,
    PVOID FileContext, PVOID Buffer, UINT64 Offset, ULONG Length,
    PULONG PBytesTransferred)
{
    MountContext* ctx = static_cast<MountContext*>(FileSystem->UserContext);
    FileContext* fileCtx = static_cast<struct FileContext*>(FileContext);
    
    if (fileCtx->isDirectory) {
        return STATUS_INVALID_PARAMETER;
    }
    
    // Clamp to file size
    if (Offset >= fileCtx->fileSize) {
        *PBytesTransferred = 0;
        return STATUS_SUCCESS;
    }
    
    ULONG toRead = Length;
    if (Offset + toRead > fileCtx->fileSize) {
        toRead = static_cast<ULONG>(fileCtx->fileSize - Offset);
    }
    
    // Read from driver
    uint32_t bytesRead = 0;
    if (!ctx->driver->ReadFile(fileCtx->path, Offset, static_cast<uint8_t*>(Buffer), toRead, &bytesRead)) {
        return STATUS_IO_DEVICE_ERROR;
    }
    
    *PBytesTransferred = bytesRead;
    
    return STATUS_SUCCESS;
}

NTSTATUS WinFspMount::Write(FSP_FILE_SYSTEM* FileSystem,
    PVOID FileContext, PVOID Buffer, UINT64 Offset, ULONG Length,
    BOOLEAN WriteToEndOfFile, BOOLEAN ConstrainedIo,
    PULONG PBytesTransferred, FSP_FSCTL_FILE_INFO* FileInfo)
{
    MountContext* ctx = static_cast<MountContext*>(FileSystem->UserContext);
    
    if (ctx->readOnly) {
        return STATUS_MEDIA_WRITE_PROTECTED;
    }
    
    // For now, read-only implementation
    return STATUS_NOT_IMPLEMENTED;
}

NTSTATUS WinFspMount::ReadDirectory(FSP_FILE_SYSTEM* FileSystem,
    PVOID FileContext, PWSTR Pattern, PWSTR Marker,
    PVOID Buffer, ULONG Length, PULONG PBytesTransferred)
{
    MountContext* ctx = static_cast<MountContext*>(FileSystem->UserContext);
    FileContext* fileCtx = static_cast<struct FileContext*>(FileContext);
    
    if (!fileCtx->isDirectory) {
        return STATUS_NOT_A_DIRECTORY;
    }
    
    // Get directory listing
    std::vector<FS::FileEntry> entries = ctx->driver->ListDirectory(fileCtx->path);
    
    // Add entries to buffer
    PUINT8 bufferEnd = (PUINT8)Buffer + Length;
    PUINT8 bufferPos = (PUINT8)Buffer;
    
    bool pastMarker = (Marker == nullptr);
    
    for (const auto& entry : entries) {
        if (!pastMarker) {
            if (entry.name == Marker) {
                pastMarker = true;
            }
            continue;
        }
        
        // Match pattern if specified
        if (Pattern && Pattern[0] != L'*') {
            // Simple pattern matching - could be improved
            if (entry.name.find(Pattern) == std::wstring::npos) {
                continue;
            }
        }
        
        // Calculate entry size
        size_t nameLen = entry.name.length() * sizeof(wchar_t);
        size_t entrySize = sizeof(FSP_FSCTL_DIR_INFO) + nameLen;
        entrySize = (entrySize + 7) & ~7; // Align to 8 bytes
        
        if (bufferPos + entrySize > bufferEnd) {
            break;
        }
        
        FSP_FSCTL_DIR_INFO* dirInfo = (FSP_FSCTL_DIR_INFO*)bufferPos;
        memset(dirInfo, 0, entrySize);
        
        dirInfo->Size = static_cast<UINT16>(entrySize);
        dirInfo->FileInfo.FileAttributes = entry.isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
        dirInfo->FileInfo.FileSize = entry.size;
        dirInfo->FileInfo.AllocationSize = (entry.size + 4095) & ~4095ULL;
        
        memcpy(dirInfo->FileNameBuf, entry.name.c_str(), nameLen);
        
        bufferPos += entrySize;
    }
    
    *PBytesTransferred = static_cast<ULONG>(bufferPos - (PUINT8)Buffer);
    
    return STATUS_SUCCESS;
}

NTSTATUS WinFspMount::GetFileInfo(FSP_FILE_SYSTEM* FileSystem,
    PVOID FileContext, FSP_FSCTL_FILE_INFO* FileInfo)
{
    FileContext* fileCtx = static_cast<struct FileContext*>(FileContext);
    
    FileInfo->FileAttributes = fileCtx->fileAttributes;
    FileInfo->ReparseTag = 0;
    FileInfo->AllocationSize = (fileCtx->fileSize + 4095) & ~4095ULL;
    FileInfo->FileSize = fileCtx->fileSize;
    FileInfo->CreationTime = *(PUINT64)&fileCtx->creationTime;
    FileInfo->LastAccessTime = *(PUINT64)&fileCtx->lastAccessTime;
    FileInfo->LastWriteTime = *(PUINT64)&fileCtx->lastWriteTime;
    FileInfo->ChangeTime = FileInfo->LastWriteTime;
    FileInfo->IndexNumber = 0;
    FileInfo->HardLinks = 0;
    
    return STATUS_SUCCESS;
}

#endif // WINFSP_ENABLED

} // namespace MacDisk::Mount
