/**
 * FileSystemDriver.h - Base interface for file system drivers
 */

#pragma once
#include <string>
#include <vector>
#include <cstdint>
#include <chrono>

namespace MacDisk::FS {

// File/Directory entry
struct FileEntry {
    std::wstring name;
    bool isDirectory;
    uint64_t size;
    std::chrono::system_clock::time_point modifiedTime;
    std::chrono::system_clock::time_point createdTime;
    uint32_t attributes;
};

// Abstract file system driver interface
class IFileSystemDriver {
public:
    virtual ~IFileSystemDriver() = default;
    
    // Identification
    virtual std::wstring GetFileSystemType() const = 0;
    virtual bool IsValid() const = 0;
    
    // Mount/Unmount
    virtual bool Mount(const std::wstring& devicePath, uint64_t partitionOffset, const std::wstring& password = L"") = 0;
    virtual void Unmount() = 0;
    
    // Directory operations
    virtual std::vector<FileEntry> ListDirectory(const std::wstring& path) = 0;
    virtual bool CreateDirectory(const std::wstring& path) = 0;
    virtual bool DeleteDirectory(const std::wstring& path) = 0;
    
    // File operations
    virtual bool ReadFile(const std::wstring& path, uint64_t offset, uint8_t* buffer, uint32_t length, uint32_t* bytesRead) = 0;
    virtual bool WriteFile(const std::wstring& path, uint64_t offset, const uint8_t* buffer, uint32_t length, uint32_t* bytesWritten) = 0;
    virtual bool DeleteFile(const std::wstring& path) = 0;
    virtual bool MoveFile(const std::wstring& oldPath, const std::wstring& newPath) = 0;
    
    // File info
    virtual bool GetFileInfo(const std::wstring& path, FileEntry& entry) = 0;
    virtual bool SetFileInfo(const std::wstring& path, const FileEntry& entry) = 0;
    
    // Volume info
    virtual uint64_t GetTotalBytes() const = 0;
    virtual uint64_t GetFreeBytes() const = 0;
    virtual std::wstring GetVolumeName() const = 0;
};

} // namespace MacDisk::FS
