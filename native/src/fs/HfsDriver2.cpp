/**
 * HfsDriver.cpp - HFS+ file system driver implementation
 */

#include "HfsDriver.h"
#include <algorithm>
#include <ctime>

namespace MacDisk::FS {

// Mac epoch is Jan 1, 1904; Windows epoch is Jan 1, 1601
// Difference is 66 years + 17 leap days = 24107 days
constexpr uint64_t MAC_TO_UNIX_EPOCH_SECONDS = 2082844800ULL;

HfsDriver::HfsDriver()
    : m_diskHandle(INVALID_HANDLE_VALUE)
    , m_partitionOffset(0)
    , m_valid(false)
    , m_journaled(false)
    , m_caseSensitive(false)
    , m_blockSize(4096)
    , m_totalBlocks(0)
    , m_freeBlocks(0)
    , m_catalogOffset(0)
    , m_catalogNodeSize(4096)
{
    memset(&m_volumeHeader, 0, sizeof(m_volumeHeader));
    memset(&m_catalogHeader, 0, sizeof(m_catalogHeader));
}

HfsDriver::~HfsDriver() {
    Unmount();
}

bool HfsDriver::Mount(const std::wstring& devicePath, uint64_t partitionOffset, const std::wstring& password) {
    Unmount();
    
    m_partitionOffset = partitionOffset;
    
    // Open physical disk
    m_diskHandle = CreateFileW(
        devicePath.c_str(),
        GENERIC_READ | GENERIC_WRITE,
        FILE_SHARE_READ | FILE_SHARE_WRITE,
        nullptr,
        OPEN_EXISTING,
        FILE_FLAG_NO_BUFFERING | FILE_FLAG_RANDOM_ACCESS,
        nullptr
    );
    
    if (m_diskHandle == INVALID_HANDLE_VALUE) {
        // Try read-only
        m_diskHandle = CreateFileW(
            devicePath.c_str(),
            GENERIC_READ,
            FILE_SHARE_READ | FILE_SHARE_WRITE,
            nullptr,
            OPEN_EXISTING,
            FILE_FLAG_NO_BUFFERING | FILE_FLAG_RANDOM_ACCESS,
            nullptr
        );
        
        if (m_diskHandle == INVALID_HANDLE_VALUE) {
            return false;
        }
    }
    
    // Read volume header
    if (!ReadVolumeHeader()) {
        Unmount();
        return false;
    }
    
    // Read catalog B-tree header
    if (!ReadCatalogBTree()) {
        // Non-fatal - may still be able to read some data
    }
    
    m_valid = true;
    return true;
}

void HfsDriver::Unmount() {
    if (m_diskHandle != INVALID_HANDLE_VALUE) {
        CloseHandle(m_diskHandle);
        m_diskHandle = INVALID_HANDLE_VALUE;
    }
    
    m_valid = false;
    m_journaled = false;
    m_caseSensitive = false;
    m_volumeName.clear();
    memset(&m_volumeHeader, 0, sizeof(m_volumeHeader));
    memset(&m_catalogHeader, 0, sizeof(m_catalogHeader));
}

bool HfsDriver::ReadVolumeHeader() {
    // HFS+ volume header is at offset 1024 from start of partition
    std::vector<uint8_t> buffer(512);
    
    if (!ReadBytes(1024, buffer.data(), 512)) {
        return false;
    }
    
    // Copy to struct
    memcpy(&m_volumeHeader, buffer.data(), sizeof(m_volumeHeader));
    
    // Check signature (big-endian)
    uint16_t sig = SwapU16(m_volumeHeader.signature);
    
    if (sig != HFS_PLUS_SIGNATURE && sig != HFSX_SIGNATURE) {
        return false;
    }
    
    m_caseSensitive = (sig == HFSX_SIGNATURE);
    
    // Convert from big-endian
    m_blockSize = SwapU32(m_volumeHeader.blockSize);
    m_totalBlocks = SwapU32(m_volumeHeader.totalBlocks);
    m_freeBlocks = SwapU32(m_volumeHeader.freeBlocks);
    
    // Check for journaling
    m_journaled = (SwapU32(m_volumeHeader.attributes) & 0x2000) != 0;  // kHFSVolumeJournaledBit
    
    // Get volume name from catalog root folder
    // For now, use generic name
    m_volumeName = m_caseSensitive ? L"HFSX Volume" : L"HFS+ Volume";
    
    return true;
}

bool HfsDriver::ReadCatalogBTree() {
    // Catalog file starts at the first extent
    uint32_t catalogStartBlock = SwapU32(m_volumeHeader.catalogFile.extents[0].startBlock);
    
    if (catalogStartBlock == 0) {
        return false;
    }
    
    m_catalogOffset = (uint64_t)catalogStartBlock * m_blockSize;
    
    // Read catalog B-tree header node (node 0)
    std::vector<uint8_t> nodeBuffer(m_blockSize);
    
    if (!ReadBlock(catalogStartBlock, nodeBuffer.data(), 1)) {
        return false;
    }
    
    // Parse node descriptor
    BTNodeDescriptor* nodeDesc = reinterpret_cast<BTNodeDescriptor*>(nodeBuffer.data());
    
    if (nodeDesc->kind != 1) {  // Header node
        return false;
    }
    
    // Header record is after node descriptor (14 bytes)
    BTHeaderRec* header = reinterpret_cast<BTHeaderRec*>(nodeBuffer.data() + sizeof(BTNodeDescriptor));
    
    memcpy(&m_catalogHeader, header, sizeof(BTHeaderRec));
    m_catalogNodeSize = SwapU16(m_catalogHeader.nodeSize);
    
    return true;
}

bool HfsDriver::ReadBlock(uint64_t blockNum, uint8_t* buffer, uint32_t blockCount) {
    uint64_t offset = blockNum * m_blockSize;
    return ReadBytes(offset, buffer, blockCount * m_blockSize);
}

bool HfsDriver::ReadBytes(uint64_t offset, uint8_t* buffer, uint32_t length) {
    if (m_diskHandle == INVALID_HANDLE_VALUE) {
        return false;
    }
    
    LARGE_INTEGER pos;
    pos.QuadPart = m_partitionOffset + offset;
    
    if (!SetFilePointerEx(m_diskHandle, pos, nullptr, FILE_BEGIN)) {
        return false;
    }
    
    // For unbuffered I/O, we may need to align the read
    // Read to aligned buffer if necessary
    uint64_t alignedOffset = (pos.QuadPart / 512) * 512;
    uint32_t preBytes = (uint32_t)(pos.QuadPart - alignedOffset);
    uint32_t totalLength = ((length + preBytes + 511) / 512) * 512;
    
    std::vector<uint8_t> alignedBuffer(totalLength);
    
    pos.QuadPart = alignedOffset;
    SetFilePointerEx(m_diskHandle, pos, nullptr, FILE_BEGIN);
    
    DWORD bytesRead = 0;
    if (!ReadFile(m_diskHandle, alignedBuffer.data(), totalLength, &bytesRead, nullptr)) {
        return false;
    }
    
    memcpy(buffer, alignedBuffer.data() + preBytes, length);
    return true;
}

std::vector<FileEntry> HfsDriver::ListDirectory(const std::wstring& path) {
    std::vector<FileEntry> entries;
    
    if (!m_valid) return entries;
    
    // TODO: Implement catalog B-tree traversal
    // For now, return root placeholder
    
    FileEntry root;
    root.name = L".";
    root.isDirectory = true;
    root.size = 0;
    root.modifiedTime = std::chrono::system_clock::now();
    root.createdTime = std::chrono::system_clock::now();
    root.attributes = FILE_ATTRIBUTE_DIRECTORY;
    
    entries.push_back(root);
    
    return entries;
}

bool HfsDriver::CreateDirectory(const std::wstring& path) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

bool HfsDriver::DeleteDirectory(const std::wstring& path) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

bool HfsDriver::ReadFile(const std::wstring& path, uint64_t offset, uint8_t* buffer, uint32_t length, uint32_t* bytesRead) {
    if (!m_valid || !buffer || !bytesRead) return false;
    
    *bytesRead = 0;
    
    // TODO: Look up file in catalog, get extents, read data
    
    return false;
}

bool HfsDriver::WriteFile(const std::wstring& path, uint64_t offset, const uint8_t* buffer, uint32_t length, uint32_t* bytesWritten) {
    if (!m_valid || !buffer || !bytesWritten) return false;
    
    *bytesWritten = 0;
    
    // TODO: Implement
    
    return false;
}

bool HfsDriver::DeleteFile(const std::wstring& path) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

bool HfsDriver::MoveFile(const std::wstring& oldPath, const std::wstring& newPath) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

bool HfsDriver::GetFileInfo(const std::wstring& path, FileEntry& entry) {
    if (!m_valid) return false;
    
    if (path == L"/" || path == L"\\") {
        entry.name = L"/";
        entry.isDirectory = true;
        entry.size = 0;
        entry.modifiedTime = MacTimeToSystemTime(SwapU32(m_volumeHeader.modifyDate));
        entry.createdTime = MacTimeToSystemTime(SwapU32(m_volumeHeader.createDate));
        entry.attributes = FILE_ATTRIBUTE_DIRECTORY;
        return true;
    }
    
    // TODO: Look up in catalog
    
    return false;
}

bool HfsDriver::SetFileInfo(const std::wstring& path, const FileEntry& entry) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

uint64_t HfsDriver::GetTotalSpace() const {
    return (uint64_t)m_totalBlocks * m_blockSize;
}

uint64_t HfsDriver::GetFreeSpace() const {
    return (uint64_t)m_freeBlocks * m_blockSize;
}

uint64_t HfsDriver::GetTotalBytes() const {
    return (uint64_t)m_totalBlocks * m_blockSize;
}

uint64_t HfsDriver::GetFreeBytes() const {
    return (uint64_t)m_freeBlocks * m_blockSize;
}
std::wstring HfsDriver::GetVolumeName() const {
    return m_volumeName;
}

std::chrono::system_clock::time_point HfsDriver::MacTimeToSystemTime(uint32_t macTime) {
    // Convert Mac absolute time to Unix time
    if (macTime < MAC_TO_UNIX_EPOCH_SECONDS) {
        return std::chrono::system_clock::from_time_t(0);
    }
    
    time_t unixTime = macTime - MAC_TO_UNIX_EPOCH_SECONDS;
    return std::chrono::system_clock::from_time_t(unixTime);
}

} // namespace MacDisk::FS
