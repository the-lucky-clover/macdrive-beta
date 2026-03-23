# Test-MacDiskDetection.ps1 - Diagnostic tool for Mac disk detection
# Run this script as Administrator to test Mac-formatted drive detection

#Requires -RunAsAdministrator

param(
    [switch]$Verbose
)

$ErrorActionPreference = "Continue"
if ($Verbose) { $VerbosePreference = "Continue" }

Write-Host "============================================" -ForegroundColor Cyan
Write-Host " MacDisk Detection Diagnostic Tool" -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""

# Function to read raw bytes from disk
function Read-RawBytes {
    param(
        [string]$DevicePath,
        [long]$Offset,
        [int]$Length
    )
    
    $stream = $null
    try {
        $stream = [System.IO.File]::Open($DevicePath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        [void]$stream.Seek($Offset, [System.IO.SeekOrigin]::Begin)
        $buffer = New-Object byte[] $Length
        $bytesRead = $stream.Read($buffer, 0, $Length)
        if ($bytesRead -lt $Length) {
            Write-Verbose "  Only read $bytesRead of $Length bytes"
        }
        return $buffer
    }
    catch {
        Write-Warning "  Failed to read from ${DevicePath} at offset ${Offset}: $($_.Exception.Message)"
        return $null
    }
    finally {
        if ($stream) { $stream.Close(); $stream.Dispose() }
    }
}

# Function to format bytes as hex string
function Format-HexString {
    param([byte[]]$Bytes, [int]$MaxLength = 16)
    if ($null -eq $Bytes -or $Bytes.Length -eq 0) { return "(empty)" }
    $len = [Math]::Min($Bytes.Length, $MaxLength)
    return ($Bytes[0..($len-1)] | ForEach-Object { $_.ToString("X2") }) -join " "
}

# Function to check for Mac file system signatures at a given offset
function Test-MacSignature {
    param(
        [string]$DevicePath,
        [long]$PartitionOffset
    )
    
    # Read 2KB from the partition start
    $buffer = Read-RawBytes -DevicePath $DevicePath -Offset $PartitionOffset -Length 2048
    
    if ($null -eq $buffer -or $buffer.Length -lt 2048) {
        return $null
    }
    
    # Check APFS container superblock magic at offset 32 from partition start ('NXSB' = 0x4253584E little-endian)
    $apfsMagic = [BitConverter]::ToUInt32($buffer, 32)
    Write-Verbose "    APFS magic at partition+32: 0x$($apfsMagic.ToString('X8')) (looking for 0x4253584E)"
    
    if ($apfsMagic -eq 0x4253584E) {
        return "APFS"
    }
    
    # Check HFS+ signature at offset 1024 from partition start (big-endian 'H+' = 0x482B or 'HX' = 0x4858)
    $hfsSigByte1 = $buffer[1024]
    $hfsSigByte2 = $buffer[1025]
    $hfsSignature = ($hfsSigByte1 -shl 8) -bor $hfsSigByte2
    Write-Verbose "    HFS+ signature at partition+1024: 0x$($hfsSignature.ToString('X4')) (looking for 0x482B or 0x4858)"
    
    if ($hfsSignature -eq 0x482B) {
        return "HFS+"
    }
    elseif ($hfsSignature -eq 0x4858) {
        return "HFSX"
    }
    
    return $null
}

# Get all physical disks
$disks = Get-CimInstance -ClassName Win32_DiskDrive

Write-Host "Found $($disks.Count) physical disk(s):" -ForegroundColor Yellow
Write-Host ""

$macDisksFound = @()

foreach ($disk in $disks) {
    Write-Host "========================================" -ForegroundColor DarkGray
    Write-Host "Disk: $($disk.DeviceID)" -ForegroundColor Green
    Write-Host "  Model: $($disk.Model)"
    Write-Host "  Size: $([math]::Round($disk.Size/1GB,2)) GB"
    Write-Host "  Interface: $($disk.InterfaceType)"
    Write-Host "  Partitions: $($disk.Partitions)"
    Write-Host ""
    
    # Get partitions for this disk
    $partitions = Get-CimInstance -Query "ASSOCIATORS OF {Win32_DiskDrive.DeviceID='$($disk.DeviceID)'} WHERE AssocClass=Win32_DiskDriveToDiskPartition" -ErrorAction SilentlyContinue
    
    if ($partitions) {
        foreach ($partition in $partitions) {
            $partitionOffset = $partition.StartingOffset
            $partitionSize = $partition.Size
            $partitionSizeGB = [math]::Round($partitionSize / 1GB, 2)
            
            Write-Host "  Partition: $($partition.Name)" -ForegroundColor Cyan
            Write-Host "    Type: $($partition.Type)"
            Write-Host "    Size: $partitionSizeGB GB"
            Write-Host "    Starting Offset: $partitionOffset bytes"
            
            # Check if this is a potential Mac partition (Unknown type or large GPT partition)
            if ($partition.Type -match 'Unknown' -or $partitionSizeGB -gt 10) {
                Write-Host "    Checking for Mac file system signatures..." -ForegroundColor Yellow
                
                $fsType = Test-MacSignature -DevicePath $disk.DeviceID -PartitionOffset $partitionOffset
                
                if ($fsType) {
                    Write-Host "    [DETECTED] $fsType File System!" -ForegroundColor Green
                    $macDisksFound += [PSCustomObject]@{
                        Disk = $disk.DeviceID
                        Model = $disk.Model
                        Partition = $partition.Name
                        FileSystem = $fsType
                        SizeGB = $partitionSizeGB
                        Offset = $partitionOffset
                    }
                }
                else {
                    Write-Host "    No Mac file system detected on this partition" -ForegroundColor DarkGray
                }
            }
            else {
                Write-Host "    Skipping (Windows partition type: $($partition.Type))" -ForegroundColor DarkGray
            }
            Write-Host ""
        }
    }
    else {
        # No partitions found via WMI - try checking raw disk at offset 0
        Write-Host "  No partitions found via WMI, checking raw disk..." -ForegroundColor Yellow
        
        $fsType = Test-MacSignature -DevicePath $disk.DeviceID -PartitionOffset 0
        
        if ($fsType) {
            Write-Host "  [DETECTED] $fsType File System on raw disk!" -ForegroundColor Green
            $macDisksFound += [PSCustomObject]@{
                Disk = $disk.DeviceID
                Model = $disk.Model
                Partition = "Raw Disk"
                FileSystem = $fsType
                SizeGB = [math]::Round($disk.Size / 1GB, 2)
                Offset = 0
            }
        }
        else {
            Write-Host "  No Mac file system detected" -ForegroundColor DarkGray
        }
    }
}

Write-Host ""
Write-Host "============================================" -ForegroundColor Cyan
Write-Host " SUMMARY" -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""

if ($macDisksFound.Count -gt 0) {
    Write-Host "Found $($macDisksFound.Count) Mac-formatted partition(s):" -ForegroundColor Green
    Write-Host ""
    foreach ($macDisk in $macDisksFound) {
        Write-Host "  * $($macDisk.FileSystem) - $($macDisk.Model)" -ForegroundColor Green
        Write-Host "    Disk: $($macDisk.Disk)"
        Write-Host "    Partition: $($macDisk.Partition)"
        Write-Host "    Size: $($macDisk.SizeGB) GB"
        Write-Host ""
    }
    Write-Host "To mount these disks, run: .\MacDisk.ps1" -ForegroundColor White
}
else {
    Write-Host "No Mac-formatted disks detected." -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Possible reasons:" -ForegroundColor DarkGray
    Write-Host "  - No Mac disks connected" -ForegroundColor DarkGray
    Write-Host "  - Disk is encrypted (FileVault/APFS encryption)" -ForegroundColor DarkGray
    Write-Host "  - Disk uses Core Storage (macOS Fusion Drive)" -ForegroundColor DarkGray
    Write-Host "  - Disk is damaged or has corrupted partition table" -ForegroundColor DarkGray
}

Write-Host ""
Write-Host "============================================" -ForegroundColor Cyan
Write-Host " Diagnostic complete" -ForegroundColor Cyan  
Write-Host "============================================" -ForegroundColor Cyan
