/**
 * ApfsDriver.h - APFS file system driver
 */

#pragma once
#include "FileSystemDriver.h"
#include <windows.h>
#include <memory>

namespace MacDisk::FS {

// APFS on-disk structures
#pragma pack(push, 1)

// APFS Container Superblock (nx_superblock_t)
struct ApfsContainerSuperblock {
    uint64_t checksum;
    uint64_t oid;
    uint64_t xid;
    uint32_t type;           // Object type
    uint32_t subtype;
    uint32_t magic;          // 'NXSB' = 0x4253584E
    uint32_t blockSize;
    uint64_t blockCount;
    uint64_t features;
    uint64_t roCompatFeatures;
    uint64_t incompatFeatures;
    uint8_t  uuid[16];
    uint64_t nextOid;
    uint64_t nextXid;
    uint32_t xpDescBlocks;
    uint32_t xpDataBlocks;
    uint64_t xpDescBase;
    uint64_t xpDataBase;
    uint32_t xpDescNext;
    uint32_t xpDataNext;
    uint32_t xpDescIndex;
    uint32_t xpDescLen;
    uint32_t xpDataIndex;
    uint32_t xpDataLen;
    uint64_t spaceman;
    uint64_t omap;
    uint64_t reaper;
    uint32_t testType;
    uint32_t maxFileSystems;
    uint64_t fsOids[100];    // Array of volume OIDs
    // ... more fields
};

// APFS Volume Superblock (apfs_superblock_t)
struct ApfsVolumeSuperblock {
    uint64_t checksum;
    uint64_t oid;
    uint64_t xid;
    uint32_t type;
    uint32_t subtype;
    uint32_t magic;          // 'APSB' = 0x42535041
    uint32_t fsIndex;
    uint64_t features;
    uint64_t roCompatFeatures;
    uint64_t incompatFeatures;
    uint64_t unmountTime;
    uint64_t fsReserveBlockCount;
    uint64_t fsQuotaBlockCount;
    uint64_t fsAllocCount;
    // Crypto state
    uint8_t  cryptoState[20];
    // Root tree info
    uint32_t rootTreeType;
    uint32_t extentRefTreeType;
    uint32_t snapMetaTreeType;
    uint64_t omap;
    uint64_t rootTree;
    uint64_t extentRefTree;
    uint64_t snapMetaTree;
    uint64_t revertToXid;
    uint64_t revertToSblock;
    // Volume name (up to 256 UTF-8 chars)
    char volumeName[256];
    // ... more fields
};

// B-Tree node header
struct BTreeNodeHeader {
    uint64_t checksum;
    uint64_t oid;
    uint64_t xid;
    uint32_t type;
    uint32_t subtype;
    uint16_t flags;
    uint16_t level;
    uint32_t keyCount;
    uint16_t tableSpace;
    uint16_t freeSpace;
    uint16_t keyFreeListOff;
    uint16_t valFreeListOff;
};

#pragma pack(pop)

// APFS Magic numbers
constexpr uint32_t APFS_CONTAINER_MAGIC = 0x4253584E;  // 'NXSB'
constexpr uint32_t APFS_VOLUME_MAGIC = 0x42535041;     // 'APSB'

class ApfsDriver : public IFileSystemDriver {
public:
    ApfsDriver();
    ~ApfsDriver() override;
    
    // IFileSystemDriver implementation
    std::wstring GetFileSystemType() const override { return L"APFS"; }
    bool IsValid() const override { return m_valid; }
    
    bool Mount(const std::wstring& devicePath, uint64_t partitionOffset, const std::wstring& password = L"") override;
    void Unmount() override;
    
    std::vector<FileEntry> ListDirectory(const std::wstring& path) override;
    bool ReadFile(const std::wstring& path, uint64_t offset, uint8_t* buffer, uint32_t length, uint32_t* bytesRead) override;
    bool WriteFile(const std::wstring& path, uint64_t offset, const uint8_t* buffer, uint32_t length, uint32_t* bytesWritten) override;
    bool DeleteFile(const std::wstring& path) override;
    bool MoveFile(const std::wstring& oldPath, const std::wstring& newPath) override;
    
    bool GetFileInfo(const std::wstring& path, FileEntry& entry) override;
    bool SetFileInfo(const std::wstring& path, const FileEntry& entry) override;
    
    uint64_t GetTotalBytes() const override;
    uint64_t GetFreeBytes() const override;
    std::wstring GetVolumeName() const override;
    
    // APFS-specific
    bool IsEncrypted() const { return m_encrypted; }
    bool Decrypt(const std::wstring& password);
    
private:
    bool ReadContainerSuperblock();
    bool ReadVolumeSuperblock();
    bool ReadBTreeNode(uint64_t oid, std::vector<uint8_t>& buffer);
    bool ParseCatalogBTree();
    
    bool ReadBlock(uint64_t blockNum, uint8_t* buffer, uint32_t blockCount = 1);
    
private:
    HANDLE m_diskHandle;
    uint64_t m_partitionOffset;
    bool m_valid;
    bool m_encrypted;
    std::wstring m_volumeName;
    
    ApfsContainerSuperblock m_containerSb;
    ApfsVolumeSuperblock m_volumeSb;
    
    uint32_t m_blockSize;
    uint64_t m_totalBlocks;
};

} // namespace MacDisk::FS
