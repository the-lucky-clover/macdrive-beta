/**
 * RawDisk.cpp - Low-level disk I/O implementation
 */

#include "RawDisk.h"
#include <winioctl.h>
#include <vector>

namespace MacDisk::Disk {

RawDisk::RawDisk()
    : m_handle(INVALID_HANDLE_VALUE)
    , m_size(0)
    , m_sectorSize(512)
    , m_writeAccess(false)
{
}

RawDisk::~RawDisk() {
    Close();
}

bool RawDisk::Open(const std::wstring& devicePath, bool writeAccess) {
    Close();
    
    DWORD access = GENERIC_READ;
    if (writeAccess) {
        access |= GENERIC_WRITE;
    }
    
    m_handle = CreateFileW(
        devicePath.c_str(),
        access,
        FILE_SHARE_READ | FILE_SHARE_WRITE,
        nullptr,
        OPEN_EXISTING,
        FILE_FLAG_NO_BUFFERING | FILE_FLAG_RANDOM_ACCESS,
        nullptr
    );
    
    if (m_handle == INVALID_HANDLE_VALUE && writeAccess) {
        // Try read-only
        m_handle = CreateFileW(
            devicePath.c_str(),
            GENERIC_READ,
            FILE_SHARE_READ | FILE_SHARE_WRITE,
            nullptr,
            OPEN_EXISTING,
            FILE_FLAG_NO_BUFFERING | FILE_FLAG_RANDOM_ACCESS,
            nullptr
        );
        writeAccess = false;
    }
    
    if (m_handle == INVALID_HANDLE_VALUE) {
        return false;
    }
    
    m_writeAccess = writeAccess;
    
    // Get disk geometry
    DISK_GEOMETRY_EX geometry;
    DWORD bytesReturned;
    
    if (DeviceIoControl(m_handle, IOCTL_DISK_GET_DRIVE_GEOMETRY_EX,
                       nullptr, 0, &geometry, sizeof(geometry),
                       &bytesReturned, nullptr)) {
        m_size = geometry.DiskSize.QuadPart;
        m_sectorSize = geometry.Geometry.BytesPerSector;
    }
    
    return true;
}

void RawDisk::Close() {
    if (m_handle != INVALID_HANDLE_VALUE) {
        CloseHandle(m_handle);
        m_handle = INVALID_HANDLE_VALUE;
    }
    m_size = 0;
    m_writeAccess = false;
}

bool RawDisk::Read(uint64_t offset, uint8_t* buffer, uint32_t length) {
    if (m_handle == INVALID_HANDLE_VALUE || !buffer || length == 0) {
        return false;
    }
    
    // Align for unbuffered I/O
    uint64_t alignedOffset = (offset / m_sectorSize) * m_sectorSize;
    uint32_t preBytes = static_cast<uint32_t>(offset - alignedOffset);
    uint32_t alignedLength = ((length + preBytes + m_sectorSize - 1) / m_sectorSize) * m_sectorSize;
    
    std::vector<uint8_t> alignedBuffer(alignedLength);
    
    LARGE_INTEGER pos;
    pos.QuadPart = alignedOffset;
    
    if (!SetFilePointerEx(m_handle, pos, nullptr, FILE_BEGIN)) {
        return false;
    }
    
    DWORD bytesRead;
    if (!ReadFile(m_handle, alignedBuffer.data(), alignedLength, &bytesRead, nullptr)) {
        return false;
    }
    
    if (bytesRead < preBytes + length) {
        return false;
    }
    
    memcpy(buffer, alignedBuffer.data() + preBytes, length);
    return true;
}

bool RawDisk::Write(uint64_t offset, const uint8_t* buffer, uint32_t length) {
    if (m_handle == INVALID_HANDLE_VALUE || !buffer || length == 0 || !m_writeAccess) {
        return false;
    }
    
    // For write, we need to read-modify-write for alignment
    uint64_t alignedOffset = (offset / m_sectorSize) * m_sectorSize;
    uint32_t preBytes = static_cast<uint32_t>(offset - alignedOffset);
    uint32_t alignedLength = ((length + preBytes + m_sectorSize - 1) / m_sectorSize) * m_sectorSize;
    
    // Read existing data
    std::vector<uint8_t> alignedBuffer(alignedLength);
    
    LARGE_INTEGER pos;
    pos.QuadPart = alignedOffset;
    
    if (!SetFilePointerEx(m_handle, pos, nullptr, FILE_BEGIN)) {
        return false;
    }
    
    DWORD bytesRead;
    if (!ReadFile(m_handle, alignedBuffer.data(), alignedLength, &bytesRead, nullptr)) {
        return false;
    }
    
    // Modify with new data
    memcpy(alignedBuffer.data() + preBytes, buffer, length);
    
    // Write back
    pos.QuadPart = alignedOffset;
    if (!SetFilePointerEx(m_handle, pos, nullptr, FILE_BEGIN)) {
        return false;
    }
    
    DWORD bytesWritten;
    if (!WriteFile(m_handle, alignedBuffer.data(), alignedLength, &bytesWritten, nullptr)) {
        return false;
    }
    
    return bytesWritten == alignedLength;
}

} // namespace MacDisk::Disk
