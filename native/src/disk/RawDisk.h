/**
 * RawDisk.h - Low-level disk I/O utilities
 */

#pragma once
#include <windows.h>
#include <string>
#include <vector>
#include <cstdint>

namespace MacDisk::Disk {

class RawDisk {
public:
    RawDisk();
    ~RawDisk();
    
    // Open physical disk
    bool Open(const std::wstring& devicePath, bool writeAccess = false);
    
    // Close disk
    void Close();
    
    // Check if open
    bool IsOpen() const { return m_handle != INVALID_HANDLE_VALUE; }
    
    // Read bytes at offset
    bool Read(uint64_t offset, uint8_t* buffer, uint32_t length);
    
    // Write bytes at offset
    bool Write(uint64_t offset, const uint8_t* buffer, uint32_t length);
    
    // Get disk size
    uint64_t GetSize() const { return m_size; }
    
    // Get sector size
    uint32_t GetSectorSize() const { return m_sectorSize; }

private:
    HANDLE m_handle;
    uint64_t m_size;
    uint32_t m_sectorSize;
    bool m_writeAccess;
};

} // namespace MacDisk::Disk
