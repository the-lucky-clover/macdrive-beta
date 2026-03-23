/**
 * ApfsDriver.cpp - APFS file system driver implementation
 */

#include "ApfsDriver.h"
#include <algorithm>
#include <codecvt>
#include <locale>

namespace MacDisk::FS {

ApfsDriver::ApfsDriver()
    : m_diskHandle(INVALID_HANDLE_VALUE)
    , m_partitionOffset(0)
    , m_valid(false)
    , m_encrypted(false)
    , m_blockSize(4096)
    , m_totalBlocks(0)
{
    memset(&m_containerSb, 0, sizeof(m_containerSb));
    memset(&m_volumeSb, 0, sizeof(m_volumeSb));
}

ApfsDriver::~ApfsDriver() {
    Unmount();
}

bool ApfsDriver::Mount(const std::wstring& devicePath, uint64_t partitionOffset, const std::wstring& password) {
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
    
    // Read container superblock
    if (!ReadContainerSuperblock()) {
        Unmount();
        return false;
    }
    
    // Check if encrypted
    if (m_containerSb.incompatFeatures & 0x01) {  // APFS_INCOMPAT_SEALED_VOLUME or encryption flag
        m_encrypted = true;
        
        if (!password.empty()) {
            if (!Decrypt(password)) {
                // Decryption failed - still mount but limited access
            }
        }
    }
    
    // Read volume superblock
    if (!ReadVolumeSuperblock()) {
        // May still be valid container without volumes
    }
    
    m_valid = true;
    return true;
}

void ApfsDriver::Unmount() {
    if (m_diskHandle != INVALID_HANDLE_VALUE) {
        CloseHandle(m_diskHandle);
        m_diskHandle = INVALID_HANDLE_VALUE;
    }
    
    m_valid = false;
    m_encrypted = false;
    m_volumeName.clear();
    memset(&m_containerSb, 0, sizeof(m_containerSb));
    memset(&m_volumeSb, 0, sizeof(m_volumeSb));
}

bool ApfsDriver::ReadContainerSuperblock() {
    // APFS container superblock is at block 0 of the partition
    // Read at partition offset
    std::vector<uint8_t> buffer(4096);
    
    if (!ReadBlock(0, buffer.data(), 1)) {
        return false;
    }
    
    // Check for APFS magic at offset 32 (after object header)
    uint32_t magic = *reinterpret_cast<uint32_t*>(&buffer[32]);
    
    if (magic != APFS_CONTAINER_MAGIC) {
        // Try alternate location or different offset
        return false;
    }
    
    // Copy superblock data
    memcpy(&m_containerSb, buffer.data(), sizeof(m_containerSb));
    
    // Get block size and count
    m_blockSize = m_containerSb.blockSize;
    m_totalBlocks = m_containerSb.blockCount;
    
    if (m_blockSize == 0 || m_blockSize > 65536) {
        m_blockSize = 4096;  // Default
    }
    
    return true;
}

bool ApfsDriver::ReadVolumeSuperblock() {
    // Volume superblock is referenced in container's fsOids array
    // For now, try to read first volume
    if (m_containerSb.maxFileSystems == 0) {
        return false;
    }
    
    uint64_t volumeOid = m_containerSb.fsOids[0];
    if (volumeOid == 0) {
        return false;
    }
    
    // In full implementation, would look up OID in object map
    // For now, extract volume name from container if available
    
    return true;
}

bool ApfsDriver::ReadBlock(uint64_t blockNum, uint8_t* buffer, uint32_t blockCount) {
    if (m_diskHandle == INVALID_HANDLE_VALUE) {
        return false;
    }
    
    LARGE_INTEGER offset;
    offset.QuadPart = m_partitionOffset + (blockNum * m_blockSize);
    
    if (!SetFilePointerEx(m_diskHandle, offset, nullptr, FILE_BEGIN)) {
        return false;
    }
    
    DWORD bytesToRead = blockCount * m_blockSize;
    DWORD bytesRead = 0;
    
    // Ensure buffer is aligned for unbuffered I/O
    if (!ReadFile(m_diskHandle, buffer, bytesToRead, &bytesRead, nullptr)) {
        return false;
    }
    
    return bytesRead == bytesToRead;
}

std::vector<FileEntry> ApfsDriver::ListDirectory(const std::wstring& path) {
    std::vector<FileEntry> entries;
    
    if (!m_valid) return entries;
    
    // TODO: Parse catalog B-tree to list directory contents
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

bool ApfsDriver::CreateDirectory(const std::wstring& path) {
    if (!m_valid) return false;
    // TODO: Implement directory creation in catalog B-tree
    return false;
}

bool ApfsDriver::DeleteDirectory(const std::wstring& path) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

bool ApfsDriver::ReadFile(const std::wstring& path, uint64_t offset, uint8_t* buffer, uint32_t length, uint32_t* bytesRead) {
    if (!m_valid || !buffer || !bytesRead) return false;
    
    *bytesRead = 0;
    
    // TODO: Look up file in catalog, get extents, read data
    // For now, placeholder
    
    return false;
}

bool ApfsDriver::WriteFile(const std::wstring& path, uint64_t offset, const uint8_t* buffer, uint32_t length, uint32_t* bytesWritten) {
    if (!m_valid || !buffer || !bytesWritten) return false;
    
    *bytesWritten = 0;
    
    // TODO: Implement file writing
    
    return false;
}

bool ApfsDriver::DeleteFile(const std::wstring& path) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

bool ApfsDriver::MoveFile(const std::wstring& oldPath, const std::wstring& newPath) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

bool ApfsDriver::GetFileInfo(const std::wstring& path, FileEntry& entry) {
    if (!m_valid) return false;
    
    // TODO: Look up file in catalog B-tree
    
    if (path == L"/" || path == L"\\") {
        entry.name = L"/";
        entry.isDirectory = true;
        entry.size = 0;
        entry.modifiedTime = std::chrono::system_clock::now();
        entry.createdTime = std::chrono::system_clock::now();
        entry.attributes = FILE_ATTRIBUTE_DIRECTORY;
        return true;
    }
    
    return false;
}

bool ApfsDriver::SetFileInfo(const std::wstring& path, const FileEntry& entry) {
    if (!m_valid) return false;
    // TODO: Implement
    return false;
}

uint64_t ApfsDriver::GetTotalBytes() const {
    return m_totalBlocks * m_blockSize;
}

uint64_t ApfsDriver::GetFreeBytes() const {
    // TODO: Read from space manager
    return 0;
}

std::wstring ApfsDriver::GetVolumeName() const {
    if (!m_volumeName.empty()) {
        return m_volumeName;
    }
    
    // Convert from volume superblock
    if (m_volumeSb.volumeName[0] != 0) {
        std::string name(m_volumeSb.volumeName);
        std::wstring_convert<std::codecvt_utf8_utf16<wchar_t>> converter;
        return converter.from_bytes(name);
    }
    
    return L"APFS Volume";
}

bool ApfsDriver::Decrypt(const std::wstring& password) {
    // TODO: Implement APFS decryption
    // APFS uses per-file encryption with keys wrapped by user password
    // This requires implementing the full key derivation and unwrapping
    
    return false;
}

} // namespace MacDisk::FS
