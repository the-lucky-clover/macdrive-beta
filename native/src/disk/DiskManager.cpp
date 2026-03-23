/**
 * DiskManager.cpp - Disk enumeration and Mac disk detection
 */

#include "DiskManager.h"
#include "../fs/ApfsDriver.h"
#include "../fs/HfsDriver.h"
#include "../mount/WinFspMount.h"
#include <setupapi.h>
#include <devguid.h>
#include <winioctl.h>
#include <ntddscsi.h>
#include <initguid.h>
#include <algorithm>
#include <sstream>

#pragma comment(lib, "setupapi.lib")

namespace MacDisk::Disk {

// APFS magic at offset 32: 'NXSB' = 0x4253584E (little-endian)
constexpr uint32_t APFS_MAGIC = 0x4253584E;

// HFS+ signature at offset 1024: 'H+' = 0x482B (big-endian, so 0x2B48 in memory)
constexpr uint16_t HFS_PLUS_SIG_BE = 0x482B;
constexpr uint16_t HFSX_SIG_BE = 0x4858;

DiskManager::DiskManager() {
}

DiskManager::~DiskManager() {
    UnmountAll();
}

void DiskManager::ScanDisks() {
    m_macDisks.clear();
    
    // Enumerate all physical disks
    auto physicalDisks = EnumeratePhysicalDisks();
    
    for (const auto& disk : physicalDisks) {
        // Get partitions
        auto partitions = GetPartitions(disk.devicePath);
        
        if (partitions.empty()) {
            // Try checking raw disk at offset 0
            std::wstring fsType = DetectFileSystem(disk.devicePath, 0);
            
            if (!fsType.empty()) {
                MacDiskInfo macDisk;
                macDisk.diskNumber = disk.diskNumber;
                macDisk.devicePath = disk.devicePath;
                macDisk.model = disk.model;
                macDisk.serialNumber = disk.serialNumber;
                macDisk.interfaceType = disk.interfaceType;
                macDisk.fileSystem = fsType;
                macDisk.partitionName = L"Raw Disk";
                macDisk.sizeBytes = disk.sizeBytes;
                macDisk.sizeGB = static_cast<double>(disk.sizeBytes) / (1024.0 * 1024.0 * 1024.0);
                macDisk.partitionOffset = 0;
                macDisk.isEncrypted = false;
                macDisk.isMounted = false;
                
                m_macDisks.push_back(macDisk);
            }
        } else {
            // Check each partition
            for (const auto& partition : partitions) {
                // Skip very small partitions
                if (partition.size < 1024 * 1024 * 1024) {  // Less than 1GB
                    // Still check if it looks like Mac partition
                    if (partition.type.find(L"Unknown") == std::wstring::npos &&
                        partition.type.find(L"GPT") == std::wstring::npos) {
                        continue;
                    }
                }
                
                std::wstring fsType = DetectFileSystem(disk.devicePath, partition.startingOffset);
                
                if (!fsType.empty()) {
                    MacDiskInfo macDisk;
                    macDisk.diskNumber = disk.diskNumber;
                    macDisk.devicePath = disk.devicePath;
                    macDisk.model = disk.model;
                    macDisk.serialNumber = disk.serialNumber;
                    macDisk.interfaceType = disk.interfaceType;
                    macDisk.fileSystem = fsType;
                    macDisk.partitionName = partition.name;
                    macDisk.sizeBytes = partition.size;
                    macDisk.sizeGB = static_cast<double>(partition.size) / (1024.0 * 1024.0 * 1024.0);
                    macDisk.partitionOffset = partition.startingOffset;
                    macDisk.isEncrypted = false;  // Would need to check APFS encryption flags
                    macDisk.isMounted = false;
                    
                    m_macDisks.push_back(macDisk);
                }
            }
        }
    }
}

std::vector<PhysicalDiskInfo> DiskManager::EnumeratePhysicalDisks() {
    std::vector<PhysicalDiskInfo> disks;
    
    // Try disk indices 0-15
    for (int i = 0; i < 16; i++) {
        std::wstring devicePath = L"\\\\.\\PhysicalDrive" + std::to_wstring(i);
        
        HANDLE hDisk = CreateFileW(
            devicePath.c_str(),
            GENERIC_READ,
            FILE_SHARE_READ | FILE_SHARE_WRITE,
            nullptr,
            OPEN_EXISTING,
            0,
            nullptr
        );
        
        if (hDisk == INVALID_HANDLE_VALUE) {
            continue;
        }
        
        PhysicalDiskInfo disk;
        disk.diskNumber = i;
        disk.devicePath = devicePath;
        
        // Get disk geometry for size
        DISK_GEOMETRY_EX geometry;
        DWORD bytesReturned;
        
        if (DeviceIoControl(hDisk, IOCTL_DISK_GET_DRIVE_GEOMETRY_EX,
                           nullptr, 0, &geometry, sizeof(geometry),
                           &bytesReturned, nullptr)) {
            disk.sizeBytes = geometry.DiskSize.QuadPart;
        }
        
        // Get storage device descriptor for model/serial
        STORAGE_PROPERTY_QUERY query = { StorageDeviceProperty, PropertyStandardQuery };
        BYTE buffer[1024];
        
        if (DeviceIoControl(hDisk, IOCTL_STORAGE_QUERY_PROPERTY,
                           &query, sizeof(query), buffer, sizeof(buffer),
                           &bytesReturned, nullptr)) {
            auto* desc = reinterpret_cast<STORAGE_DEVICE_DESCRIPTOR*>(buffer);
            
            if (desc->VendorIdOffset) {
                std::string vendor(reinterpret_cast<char*>(buffer + desc->VendorIdOffset));
                disk.model = std::wstring(vendor.begin(), vendor.end());
            }
            
            if (desc->ProductIdOffset) {
                std::string product(reinterpret_cast<char*>(buffer + desc->ProductIdOffset));
                if (!disk.model.empty()) disk.model += L" ";
                disk.model += std::wstring(product.begin(), product.end());
            }
            
            if (desc->SerialNumberOffset && desc->SerialNumberOffset != 0) {
                std::string serial(reinterpret_cast<char*>(buffer + desc->SerialNumberOffset));
                disk.serialNumber = std::wstring(serial.begin(), serial.end());
            }
            
            switch (desc->BusType) {
                case BusTypeUsb: disk.interfaceType = L"USB"; break;
                case BusTypeSata: disk.interfaceType = L"SATA"; break;
                case BusTypeNvme: disk.interfaceType = L"NVMe"; break;
                case BusTypeScsi: disk.interfaceType = L"SCSI"; break;
                case BusTypeAta: disk.interfaceType = L"ATA"; break;
                default: disk.interfaceType = L"Unknown"; break;
            }
        }
        
        // Trim strings
        while (!disk.model.empty() && disk.model.back() == L' ') {
            disk.model.pop_back();
        }
        
        if (disk.model.empty()) {
            disk.model = L"Unknown Disk";
        }
        
        CloseHandle(hDisk);
        disks.push_back(disk);
    }
    
    return disks;
}

std::vector<PartitionInfo> DiskManager::GetPartitions(const std::wstring& devicePath) {
    std::vector<PartitionInfo> partitions;
    
    HANDLE hDisk = CreateFileW(
        devicePath.c_str(),
        GENERIC_READ,
        FILE_SHARE_READ | FILE_SHARE_WRITE,
        nullptr,
        OPEN_EXISTING,
        0,
        nullptr
    );
    
    if (hDisk == INVALID_HANDLE_VALUE) {
        return partitions;
    }
    
    // Get partition layout
    BYTE buffer[4096];
    DWORD bytesReturned;
    
    if (DeviceIoControl(hDisk, IOCTL_DISK_GET_DRIVE_LAYOUT_EX,
                       nullptr, 0, buffer, sizeof(buffer),
                       &bytesReturned, nullptr)) {
        auto* layout = reinterpret_cast<DRIVE_LAYOUT_INFORMATION_EX*>(buffer);
        
        for (DWORD i = 0; i < layout->PartitionCount; i++) {
            auto& part = layout->PartitionEntry[i];
            
            // Skip empty entries
            if (part.PartitionLength.QuadPart == 0) {
                continue;
            }
            
            PartitionInfo info;
            info.partitionNumber = part.PartitionNumber;
            info.startingOffset = part.StartingOffset.QuadPart;
            info.size = part.PartitionLength.QuadPart;
            
            std::wstringstream ss;
            ss << L"Partition #" << part.PartitionNumber;
            info.name = ss.str();
            
            if (layout->PartitionStyle == PARTITION_STYLE_GPT) {
                info.type = L"GPT";
                // Could decode partition type GUID here
            } else if (layout->PartitionStyle == PARTITION_STYLE_MBR) {
                info.type = L"MBR Type " + std::to_wstring(part.Mbr.PartitionType);
            } else {
                info.type = L"Unknown";
            }
            
            partitions.push_back(info);
        }
    }
    
    CloseHandle(hDisk);
    return partitions;
}

std::wstring DiskManager::DetectFileSystem(const std::wstring& devicePath, uint64_t offset) {
    // Read 2KB to check both APFS and HFS+ signatures
    uint8_t buffer[2048];
    
    if (!ReadDiskBytes(devicePath, offset, buffer, sizeof(buffer))) {
        return L"";
    }
    
    // Check APFS magic at offset 32
    uint32_t apfsMagic = *reinterpret_cast<uint32_t*>(&buffer[32]);
    if (apfsMagic == APFS_MAGIC) {
        return L"APFS";
    }
    
    // Check HFS+ signature at offset 1024
    uint16_t hfsSig = *reinterpret_cast<uint16_t*>(&buffer[1024]);
    // Convert from big-endian
    hfsSig = (hfsSig >> 8) | (hfsSig << 8);
    
    if (hfsSig == HFS_PLUS_SIG_BE) {
        return L"HFS+";
    }
    if (hfsSig == HFSX_SIG_BE) {
        return L"HFSX";
    }
    
    return L"";
}

bool DiskManager::ReadDiskBytes(const std::wstring& devicePath, uint64_t offset, uint8_t* buffer, uint32_t length) {
    HANDLE hDisk = CreateFileW(
        devicePath.c_str(),
        GENERIC_READ,
        FILE_SHARE_READ | FILE_SHARE_WRITE,
        nullptr,
        OPEN_EXISTING,
        FILE_FLAG_NO_BUFFERING,
        nullptr
    );
    
    if (hDisk == INVALID_HANDLE_VALUE) {
        return false;
    }
    
    // Align offset and length for unbuffered I/O
    uint64_t alignedOffset = (offset / 512) * 512;
    uint32_t preBytes = static_cast<uint32_t>(offset - alignedOffset);
    uint32_t alignedLength = ((length + preBytes + 511) / 512) * 512;
    
    std::vector<uint8_t> alignedBuffer(alignedLength);
    
    LARGE_INTEGER pos;
    pos.QuadPart = alignedOffset;
    SetFilePointerEx(hDisk, pos, nullptr, FILE_BEGIN);
    
    DWORD bytesRead;
    BOOL success = ReadFile(hDisk, alignedBuffer.data(), alignedLength, &bytesRead, nullptr);
    
    CloseHandle(hDisk);
    
    if (!success || bytesRead < preBytes + length) {
        return false;
    }
    
    memcpy(buffer, alignedBuffer.data() + preBytes, length);
    return true;
}

bool DiskManager::IsWinFspInstalled() const {
    // Check common WinFsp paths
    const wchar_t* paths[] = {
        L"C:\\Program Files (x86)\\WinFsp\\bin\\winfsp-x64.dll",
        L"C:\\Program Files\\WinFsp\\bin\\winfsp-x64.dll"
    };
    
    for (const auto& path : paths) {
        if (GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES) {
            return true;
        }
    }
    
    return false;
}

wchar_t DiskManager::GetNextDriveLetter() {
    DWORD driveMask = GetLogicalDrives();
    
    // Prefer M for Mac
    const wchar_t* preferred = L"MNOPQRSTUVWXYZ";
    
    for (const wchar_t* p = preferred; *p; p++) {
        int bit = *p - L'A';
        if (!(driveMask & (1 << bit))) {
            return *p;
        }
    }
    
    // Fallback
    for (wchar_t c = L'D'; c <= L'Z'; c++) {
        int bit = c - L'A';
        if (!(driveMask & (1 << bit))) {
            return c;
        }
    }
    
    return 0;
}

bool DiskManager::MountDisk(int index, const std::wstring& password, std::wstring& mountPoint) {
    if (index < 0 || index >= static_cast<int>(m_macDisks.size())) {
        return false;
    }
    
    auto& disk = m_macDisks[index];
    
    if (disk.isMounted) {
        mountPoint = disk.mountPoint;
        return true;
    }
    
    if (!IsWinFspInstalled()) {
        return false;
    }
    
    // Create appropriate driver
    std::shared_ptr<FS::IFileSystemDriver> driver;
    
    if (disk.fileSystem == L"APFS") {
        driver = std::make_shared<FS::ApfsDriver>();
    } else if (disk.fileSystem == L"HFS+" || disk.fileSystem == L"HFSX") {
        driver = std::make_shared<FS::HfsDriver>();
    } else {
        return false;
    }
    
    // Mount the volume
    if (!driver->Mount(disk.devicePath, disk.partitionOffset, password)) {
        return false;
    }
    
    // Get drive letter
    wchar_t driveLetter = GetNextDriveLetter();
    if (driveLetter == 0) {
        driver->Unmount();
        return false;
    }
    
    mountPoint = std::wstring(1, driveLetter) + L":";
    
#ifdef WINFSP_ENABLED
    // Create WinFsp file system
    if (!Mount::CreateWinFspFileSystem(driver, mountPoint)) {
        driver->Unmount();
        return false;
    }
#endif
    
    disk.isMounted = true;
    disk.mountPoint = mountPoint;
    m_mountedDrivers.push_back(driver);
    
    return true;
}

bool DiskManager::UnmountDisk(int index) {
    if (index < 0 || index >= static_cast<int>(m_macDisks.size())) {
        return false;
    }
    
    auto& disk = m_macDisks[index];
    
    if (!disk.isMounted) {
        return true;
    }
    
#ifdef WINFSP_ENABLED
    Mount::UnmountWinFspFileSystem(disk.mountPoint);
#endif
    
    disk.isMounted = false;
    disk.mountPoint.clear();
    
    return true;
}

void DiskManager::UnmountAll() {
    for (size_t i = 0; i < m_macDisks.size(); i++) {
        UnmountDisk(static_cast<int>(i));
    }
    
    for (auto& driver : m_mountedDrivers) {
        if (driver) {
            driver->Unmount();
        }
    }
    m_mountedDrivers.clear();
}

} // namespace MacDisk::Disk
