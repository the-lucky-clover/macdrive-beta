/**
 * HfsDriver.h - HFS+ file system driver
 */

#pragma once
#include "FileSystemDriver.h"
#include <windows.h>
#include <memory>
#include <map>

namespace MacDisk::FS {

// HFS+ on-disk structures
#pragma pack(push, 1)

// HFS+ Volume Header (at offset 1024)
struct HfsPlusVolumeHeader {
    uint16_t signature;         // 'H+' = 0x482B or 'HX' = 0x4858
    uint16_t version;           // 4 or 5
    uint32_t attributes;
    uint32_t lastMountedVersion;
    uint32_t journalInfoBlock;
    
    uint32_t createDate;        // Mac absolute time (seconds since 1904)
    uint32_t modifyDate;
    uint32_t backupDate;
    uint32_t checkedDate;
    
    uint32_t fileCount;
    uint32_t folderCount;
    
    uint32_t blockSize;
    uint32_t totalBlocks;
    uint32_t freeBlocks;
    
    uint32_t nextAllocation;
    uint32_t rsrcClumpSize;
    uint32_t dataClumpSize;
    uint32_t nextCatalogID;
    
    uint32_t writeCount;
    uint64_t encodingsBitmap;
    
    uint32_t finderInfo[8];
    
    // Fork data for allocation file
    struct {
        uint64_t logicalSize;
        uint32_t clumpSize;
        uint32_t totalBlocks;
        struct {
            uint32_t startBlock;
            uint32_t blockCount;
        } extents[8];
    } allocationFile;
    
    // Fork data for extents overflow file
    struct {
        uint64_t logicalSize;
        uint32_t clumpSize;
        uint32_t totalBlocks;
        struct {
            uint32_t startBlock;
            uint32_t blockCount;
        } extents[8];
    } extentsFile;
    
    // Fork data for catalog file
    struct {
        uint64_t logicalSize;
        uint32_t clumpSize;
        uint32_t totalBlocks;
        struct {
            uint32_t startBlock;
            uint32_t blockCount;
        } extents[8];
    } catalogFile;
    
    // Fork data for attributes file
    struct {
        uint64_t logicalSize;
        uint32_t clumpSize;
        uint32_t totalBlocks;
        struct {
            uint32_t startBlock;
            uint32_t blockCount;
        } extents[8];
    } attributesFile;
    
    // Fork data for startup file
    struct {
        uint64_t logicalSize;
        uint32_t clumpSize;
        uint32_t totalBlocks;
        struct {
            uint32_t startBlock;
            uint32_t blockCount;
        } extents[8];
    } startupFile;
};

// B-Tree Node Descriptor
struct BTNodeDescriptor {
    uint32_t fLink;         // Next node at same level
    uint32_t bLink;         // Previous node at same level
    int8_t   kind;          // Node type: -1=leaf, 0=index, 1=header, 2=map
    uint8_t  height;        // Level in tree (0 for leaf)
    uint16_t numRecords;    // Number of records
    uint16_t reserved;
};

// B-Tree Header Record
struct BTHeaderRec {
    uint16_t treeDepth;
    uint32_t rootNode;
    uint32_t leafRecords;
    uint32_t firstLeafNode;
    uint32_t lastLeafNode;
    uint16_t nodeSize;
    uint16_t maxKeyLength;
    uint32_t totalNodes;
    uint32_t freeNodes;
    uint16_t reserved1;
    uint32_t clumpSize;
    uint8_t  btreeType;
    uint8_t  keyCompareType;
    uint32_t attributes;
    uint32_t reserved3[16];
};

// HFS+ Catalog Key
struct HfsPlusCatalogKey {
    uint16_t keyLength;
    uint32_t parentID;
    uint16_t nameLength;
    // Followed by name (UTF-16BE)
};

// HFS+ Catalog Folder Record
struct HfsPlusCatalogFolder {
    int16_t  recordType;    // 1 = folder
    uint16_t flags;
    uint32_t valence;       // Items in folder
    uint32_t folderID;
    uint32_t createDate;
    uint32_t contentModDate;
    uint32_t attributeModDate;
    uint32_t accessDate;
    uint32_t backupDate;
    // Permissions
    uint32_t ownerID;
    uint32_t groupID;
    uint8_t  adminFlags;
    uint8_t  ownerFlags;
    uint16_t fileMode;
    union {
        uint32_t iNodeNum;
        uint32_t linkCount;
        uint32_t rawDevice;
    } special;
    // Finder info
    uint8_t  userInfo[16];
    uint8_t  finderInfo[16];
    uint32_t textEncoding;
    uint32_t reserved;
};

// HFS+ Catalog File Record
struct HfsPlusCatalogFile {
    int16_t  recordType;    // 2 = file
    uint16_t flags;
    uint32_t reserved1;
    uint32_t fileID;
    uint32_t createDate;
    uint32_t contentModDate;
    uint32_t attributeModDate;
    uint32_t accessDate;
    uint32_t backupDate;
    // Permissions
    uint32_t ownerID;
    uint32_t groupID;
    uint8_t  adminFlags;
    uint8_t  ownerFlags;
    uint16_t fileMode;
    union {
        uint32_t iNodeNum;
        uint32_t linkCount;
        uint32_t rawDevice;
    } special;
    // Finder info
    uint8_t  userInfo[16];
    uint8_t  finderInfo[16];
    uint32_t textEncoding;
    uint32_t reserved2;
    // Data fork
    uint64_t dataLogicalSize;
    uint32_t dataClumpSize;
    uint32_t dataTotalBlocks;
    struct {
        uint32_t startBlock;
        uint32_t blockCount;
    } dataExtents[8];
    // Resource fork
    uint64_t rsrcLogicalSize;
    uint32_t rsrcClumpSize;
    uint32_t rsrcTotalBlocks;
    struct {
        uint32_t startBlock;
        uint32_t blockCount;
    } rsrcExtents[8];
};

#pragma pack(pop)

// HFS+ signature values
constexpr uint16_t HFS_PLUS_SIGNATURE = 0x482B;   // 'H+' in big-endian
constexpr uint16_t HFSX_SIGNATURE = 0x4858;       // 'HX' in big-endian

// Record types
constexpr int16_t kHFSPlusFolderRecord = 0x0001;
constexpr int16_t kHFSPlusFileRecord = 0x0002;
constexpr int16_t kHFSPlusFolderThreadRecord = 0x0003;
constexpr int16_t kHFSPlusFileThreadRecord = 0x0004;

class HfsDriver : public IFileSystemDriver {
public:
    HfsDriver();
    ~HfsDriver() override;
    
    std::wstring GetFileSystemType() const override { return L"HFS+"; }
    bool IsValid() const override { return m_valid; }
    
    bool Mount(const std::wstring& devicePath, uint64_t partitionOffset, const std::wstring& password = L"") override;
    void Unmount() override;
    
    std::vector<FileEntry> ListDirectory(const std::wstring& path) override;
    bool CreateDirectory(const std::wstring& path) override;
    bool DeleteDirectory(const std::wstring& path) override;
    
    bool ReadFile(const std::wstring& path, uint64_t offset, uint8_t* buffer, uint32_t length, uint32_t* bytesRead) override;
    bool WriteFile(const std::wstring& path, uint64_t offset, const uint8_t* buffer, uint32_t length, uint32_t* bytesWritten) override;
    bool DeleteFile(const std::wstring& path) override;
    bool MoveFile(const std::wstring& oldPath, const std::wstring& newPath) override;
    
    bool GetFileInfo(const std::wstring& path, FileEntry& entry) override;
    bool SetFileInfo(const std::wstring& path, const FileEntry& entry) override;
    
    uint64_t GetTotalBytes() const override;
    uint64_t GetFreeBytes() const override;
    std::wstring GetVolumeName() const override;
    
    // HFS+-specific
    bool IsJournaled() const { return m_journaled; }
    bool IsCaseSensitive() const { return m_caseSensitive; }

private:
    bool ReadVolumeHeader();
    bool ReadCatalogBTree();
    bool ReadNode(uint64_t nodeOffset, std::vector<uint8_t>& buffer);
    
    uint32_t FindCatalogEntry(uint32_t parentID, const std::wstring& name);
    bool ReadCatalogRecord(uint32_t cnid, void* record, int16_t* recordType);
    
    bool ReadBlock(uint64_t blockNum, uint8_t* buffer, uint32_t blockCount = 1);
    bool ReadBytes(uint64_t offset, uint8_t* buffer, uint32_t length);
    
    // Convert Mac timestamp to Windows
    static std::chrono::system_clock::time_point MacTimeToSystemTime(uint32_t macTime);
    
    // Big-endian conversion
    static uint16_t SwapU16(uint16_t val) {
        return (val >> 8) | (val << 8);
    }
    static uint32_t SwapU32(uint32_t val) {
        return ((val >> 24) & 0xFF) |
               ((val >> 8) & 0xFF00) |
               ((val << 8) & 0xFF0000) |
               ((val << 24) & 0xFF000000);
    }
    static uint64_t SwapU64(uint64_t val) {
        return ((uint64_t)SwapU32((uint32_t)val) << 32) | SwapU32((uint32_t)(val >> 32));
    }

private:
    HANDLE m_diskHandle;
    uint64_t m_partitionOffset;
    bool m_valid;
    bool m_journaled;
    bool m_caseSensitive;
    std::wstring m_volumeName;
    
    HfsPlusVolumeHeader m_volumeHeader;
    BTHeaderRec m_catalogHeader;
    
    uint32_t m_blockSize;
    uint32_t m_totalBlocks;
    uint32_t m_freeBlocks;
    
    // Catalog file data
    uint64_t m_catalogOffset;
    uint32_t m_catalogNodeSize;
};

} // namespace MacDisk::FS
