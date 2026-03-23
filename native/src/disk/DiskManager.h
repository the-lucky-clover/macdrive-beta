/**
 * DiskManager.h - Manages disk enumeration and Mac disk detection
 */

#pragma once
#include <windows.h>
#include <string>
#include <vector>
#include <memory>

namespace MacDisk::FS {
    class IFileSystemDriver;
}

namespace MacDisk::Disk {

// Information about a detected Mac disk
struct MacDiskInfo {
    int diskNumber;
    std::wstring devicePath;        // \\.\PhysicalDriveX
    std::wstring model;
    std::wstring serialNumber;
    std::wstring interfaceType;
    std::wstring fileSystem;        // "APFS" or "HFS+"
    std::wstring partitionName;
    uint64_t sizeBytes;
    double sizeGB;
    uint64_t partitionOffset;
    bool isEncrypted;
    bool isMounted;
    std::wstring mountPoint;
};

// Raw disk information from Windows
struct PhysicalDiskInfo {
    int diskNumber;
    std::wstring devicePath;
    std::wstring model;
    std::wstring serialNumber;
    std::wstring interfaceType;
    uint64_t sizeBytes;
};

// Partition information
struct PartitionInfo {
    int partitionNumber;
    std::wstring name;
    std::wstring type;
    uint64_t startingOffset;
    uint64_t size;
};

class DiskManager {
public:
    DiskManager();
    ~DiskManager();
    
    // Scan for Mac disks
    void ScanDisks();
    
    // Get detected Mac disks
    const std::vector<MacDiskInfo>& GetMacDisks() const { return m_macDisks; }
    
    // Check if WinFsp is installed
    bool IsWinFspInstalled() const;
    
    // Mount a Mac disk
    bool MountDisk(int index, const std::wstring& password, std::wstring& mountPoint);
    
    // Unmount a specific disk
    bool UnmountDisk(int index);
    
    // Unmount all
    void UnmountAll();
    
private:
    // Enumerate physical disks
    std::vector<PhysicalDiskInfo> EnumeratePhysicalDisks();
    
    // Get partitions for a disk
    std::vector<PartitionInfo> GetPartitions(const std::wstring& devicePath);
    
    // Detect Mac file system at offset
    std::wstring DetectFileSystem(const std::wstring& devicePath, uint64_t offset);
    
    // Read raw bytes from disk
    bool ReadDiskBytes(const std::wstring& devicePath, uint64_t offset, uint8_t* buffer, uint32_t length);
    
    // Get next available drive letter
    wchar_t GetNextDriveLetter();

private:
    std::vector<MacDiskInfo> m_macDisks;
    std::vector<std::shared_ptr<FS::IFileSystemDriver>> m_mountedDrivers;
};

} // namespace MacDisk::Disk
