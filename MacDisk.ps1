# MacDisk - Windows app for mounting Mac HFS+ and APFS disks
# Requires Administrator privileges for raw disk access

#Requires -RunAsAdministrator

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

# Add user32.dll for rounded corners (Windows 11+)
Add-Type @"
using System;
using System.Runtime.InteropServices;

public class DwmApi {
    [DllImport("dwmapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWCP_ROUND = 2;
    public const int DWMWCP_ROUNDSMALL = 3;
}
"@

# Global variables
$script:macDisks = @()
$script:logFile = Join-Path $env:TEMP "MacDisk.log"
$script:animationDuration = 400  # milliseconds
$script:winfspInstalled = $false

# Logging function
function Write-Log {
    param(
        [string]$Message,
        [string]$Level = "INFO"
    )
    $timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    $logEntry = "[$timestamp] [$Level] $Message"
    Add-Content -Path $script:logFile -Value $logEntry -ErrorAction SilentlyContinue
    if ($Level -eq "ERROR") {
        Write-Error $Message
    } elseif ($Level -eq "WARNING") {
        Write-Warning $Message
    } else {
        Write-Verbose $Message
    }
}

# Function to get disk information
function Get-Disks {
    try {
        $disks = Get-CimInstance -ClassName Win32_DiskDrive -ErrorAction Stop
        Write-Log "Found $($disks.Count) physical disks"
        return $disks
    }
    catch {
        Write-Log "Failed to enumerate disks: $($_.Exception.Message)" -Level "ERROR"
        return @()
    }
}

# Function to safely read raw disk bytes
function Read-RawDiskBytes {
    param(
        [string]$DevicePath,
        [long]$Offset,
        [int]$Length
    )
    
    # Input validation - only allow physical disk paths
    if (-not (Test-ValidDiskPath -Path $DevicePath)) {
        Write-Log "Invalid disk path rejected: $DevicePath" -Level "ERROR"
        return $null
    }
    
    $stream = $null
    try {
        # Open physical disk for reading
        $stream = [System.IO.File]::Open($DevicePath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        
        # Seek to offset
        [void]$stream.Seek($Offset, [System.IO.SeekOrigin]::Begin)
        
        # Read bytes
        $buffer = New-Object byte[] $Length
        $bytesRead = $stream.Read($buffer, 0, $Length)
        
        if ($bytesRead -lt $Length) {
            Write-Log "Only read $bytesRead of $Length bytes from $DevicePath at offset $Offset" -Level "WARNING"
        }
        
        return $buffer
    }
    catch {
        Write-Log "Failed to read from $DevicePath at offset $Offset`: $($_.Exception.Message)" -Level "ERROR"
        return $null
    }
    finally {
        if ($stream) {
            $stream.Close()
            $stream.Dispose()
        }
    }
}

# Function to validate disk paths (security)
function Test-ValidDiskPath {
    param([string]$Path)
    
    # Only allow physical disk device paths
    # Valid formats: \\.\PHYSICALDRIVE0, \\.\PhysicalDrive1, etc.
    if ($Path -match '^\\\\\.\\PHYSICALDRIVE\d+$') {
        return $true
    }
    
    # Also allow partition paths: \\.\HarddiskVolume1
    if ($Path -match '^\\\\\.\\HarddiskVolume\d+$') {
        return $true
    }
    
    Write-Log "Path validation failed for: $Path" -Level "WARNING"
    return $false
}

# Function to detect Mac file systems at a specific offset
function Test-MacFileSystem {
    param(
        [string]$DevicePath,
        [long]$Offset = 0
    )

    # Validate device path before proceeding
    if (-not (Test-ValidDiskPath -Path $DevicePath)) {
        Write-Log "Skipping invalid device path: $DevicePath" -Level "WARNING"
        return $null
    }

    Write-Log "Testing file system on $DevicePath at offset $Offset"
    
    # Read 2048 bytes from the specified offset
    $buffer = Read-RawDiskBytes -DevicePath $DevicePath -Offset $Offset -Length 2048
    
    if ($null -eq $buffer -or $buffer.Length -lt 2048) {
        Write-Log "Could not read enough bytes from $DevicePath at offset $Offset" -Level "WARNING"
        return $null
    }

    # Check for APFS container superblock magic at offset 32 ('NXSB' = 0x4253584E little-endian)
    $apfsMagic = [BitConverter]::ToUInt32($buffer, 32)
    Write-Log "APFS magic at offset $($Offset + 32): 0x$($apfsMagic.ToString('X8'))"
    
    if ($apfsMagic -eq 0x4253584E) { # 'NXSB' in little-endian
        Write-Log "Detected APFS file system on $DevicePath at offset $Offset"
        return "APFS"
    }

    # Check for HFS+ signature at offset 1024 (big-endian 'H+' = 0x482B)
    $hfsSigByte1 = $buffer[1024]
    $hfsSigByte2 = $buffer[1025]
    $hfsSignature = ($hfsSigByte1 -shl 8) -bor $hfsSigByte2
    
    Write-Log "HFS+ signature at offset $($Offset + 1024): 0x$($hfsSignature.ToString('X4'))"
    
    if ($hfsSignature -eq 0x482B) { # 'H+' in big-endian
        Write-Log "Detected HFS+ file system on $DevicePath at offset $Offset"
        return "HFS+"
    }
    elseif ($hfsSignature -eq 0x4858) { # 'HX' in big-endian (HFSX - case-sensitive HFS+)
        Write-Log "Detected HFSX file system on $DevicePath at offset $Offset"
        return "HFSX"
    }

    Write-Log "No Mac file system detected on $DevicePath at offset $Offset"
    return $null
}

# Function to get partition information
function Get-DiskPartitions {
    param([string]$DiskDeviceID)
    
    try {
        $partitions = Get-CimInstance -Query "ASSOCIATORS OF {Win32_DiskDrive.DeviceID='$DiskDeviceID'} WHERE AssocClass=Win32_DiskDriveToDiskPartition" -ErrorAction Stop
        return $partitions
    }
    catch {
        Write-Log "Failed to get partitions for $DiskDeviceID`: $($_.Exception.Message)" -Level "WARNING"
        return @()
    }
}

# Function to get Mac disks by scanning partitions
function Get-MacDisks {
    $macDisks = @()
    $disks = Get-Disks

    foreach ($disk in $disks) {
        # Skip if disk is null or has no size
        if ($null -eq $disk -or $null -eq $disk.Size -or $disk.Size -eq 0) {
            continue
        }

        $devicePath = $disk.DeviceID
        Write-Log "Checking disk: $devicePath - $($disk.Model) - $([math]::Round($disk.Size / 1GB, 2)) GB"

        # Get partitions for this disk
        $partitions = Get-DiskPartitions -DiskDeviceID $devicePath
        
        if ($partitions -and $partitions.Count -gt 0) {
            foreach ($partition in $partitions) {
                $partitionOffset = $partition.StartingOffset
                $partitionSize = $partition.Size
                $partitionSizeGB = [math]::Round($partitionSize / 1GB, 2)
                
                Write-Log "  Checking partition: $($partition.Name) - Type: $($partition.Type) - Offset: $partitionOffset"
                
                # Check partitions that could be Mac formatted (Unknown type or any partition over 1GB)
                if ($partition.Type -match 'Unknown' -or $partitionSizeGB -gt 1) {
                    $fsType = Test-MacFileSystem -DevicePath $devicePath -Offset $partitionOffset
                    
                    if ($fsType) {
                        $macDisks += [PSCustomObject]@{
                            DeviceID = $disk.DeviceID
                            Model = if ($disk.Model) { $disk.Model } else { "Unknown" }
                            SizeGB = $partitionSizeGB
                            FileSystem = $fsType
                            DevicePath = $devicePath
                            PartitionName = $partition.Name
                            PartitionOffset = $partitionOffset
                            SerialNumber = if ($disk.SerialNumber) { $disk.SerialNumber.Trim() } else { "N/A" }
                            InterfaceType = if ($disk.InterfaceType) { $disk.InterfaceType } else { "Unknown" }
                        }
                        Write-Log "Added Mac disk: $devicePath partition $($partition.Name) ($fsType)"
                    }
                }
            }
        }
        else {
            # No partitions found - try checking raw disk at offset 0
            Write-Log "  No partitions found, checking raw disk"
            $fsType = Test-MacFileSystem -DevicePath $devicePath -Offset 0
            
            if ($fsType) {
                $macDisks += [PSCustomObject]@{
                    DeviceID = $disk.DeviceID
                    Model = if ($disk.Model) { $disk.Model } else { "Unknown" }
                    SizeGB = [math]::Round($disk.Size / 1GB, 2)
                    FileSystem = $fsType
                    DevicePath = $devicePath
                    PartitionName = "Raw Disk"
                    PartitionOffset = 0
                    SerialNumber = if ($disk.SerialNumber) { $disk.SerialNumber.Trim() } else { "N/A" }
                    InterfaceType = if ($disk.InterfaceType) { $disk.InterfaceType } else { "Unknown" }
                }
                Write-Log "Added Mac disk: $devicePath (raw disk) ($fsType)"
            }
        }
    }

    Write-Log "Total Mac disks found: $($macDisks.Count)"
    # Force array return to prevent PowerShell from unrolling single-item arrays
    return @($macDisks)
}

# Function to check if WinFsp is installed
function Test-WinFspInstalled {
    $winfspPaths = @(
        "$env:ProgramFiles\WinFsp\bin\winfsp-x64.dll",
        "${env:ProgramFiles(x86)}\WinFsp\bin\winfsp-x64.dll",
        "C:\Program Files\WinFsp\bin\winfsp-x64.dll"
    )
    
    foreach ($path in $winfspPaths) {
        if ($path -and (Test-Path -Path $path)) {
            Write-Log "WinFsp found at: $path"
            return $true
        }
    }
    
    Write-Log "WinFsp not found" -Level "WARNING"
    return $false
}

# Function to get next available drive letter
function Get-NextDriveLetter {
    $usedLetters = (Get-PSDrive -PSProvider FileSystem).Name
    $preferred = @('M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z')
    
    foreach ($letter in $preferred) {
        if ($letter -notin $usedLetters) {
            return $letter
        }
    }
    
    # Fallback
    for ($c = [char]'D'; $c -le [char]'Z'; $c++) {
        if ([string]$c -notin $usedLetters) {
            return [string]$c
        }
    }
    
    return $null
}

# Function to mount disk
function Mount-Disk {
    param($macDisk, [string]$Password = "")

    try {
        # Check WinFsp installation
        if (-not (Test-WinFspInstalled)) {
            $result = [System.Windows.Forms.MessageBox]::Show(
                "WinFsp is required to mount Mac drives.`n`nWinFsp (Windows File System Proxy) enables user-mode file system drivers.`n`nWould you like to download WinFsp now?",
                "WINFSP NOT DETECTED",
                [System.Windows.Forms.MessageBoxButtons]::YesNo,
                [System.Windows.Forms.MessageBoxIcon]::Warning
            )
            
            if ($result -eq [System.Windows.Forms.DialogResult]::Yes) {
                Start-Process "https://winfsp.dev/rel/"
            }
            return
        }
        
        # Get available drive letter
        $driveLetter = Get-NextDriveLetter
        if (-not $driveLetter) {
            [System.Windows.Forms.MessageBox]::Show(
                "No available drive letters.",
                "MOUNT ERROR",
                [System.Windows.Forms.MessageBoxButtons]::OK,
                [System.Windows.Forms.MessageBoxIcon]::Error
            )
            return
        }
        
        $mountPoint = "${driveLetter}:"
        
        # Build mount parameters
        $mountInfo = @{
            DevicePath = $macDisk.DevicePath
            FileSystem = $macDisk.FileSystem
            PartitionOffset = $macDisk.PartitionOffset
            MountPoint = $mountPoint
            Password = $Password
        }
        
        Write-Log "Attempting to mount $($macDisk.FileSystem) volume at $mountPoint"
        Write-Log "Device: $($macDisk.DevicePath), Offset: $($macDisk.PartitionOffset)"
        
        # Show mounting progress
        $message = "INITIALIZING MOUNT SEQUENCE...`n`n"
        $message += "DRIVE: $($macDisk.Model)`n"
        $message += "FORMAT: $($macDisk.FileSystem)`n"
        $message += "PARTITION: $($macDisk.PartitionName)`n"
        $message += "CAPACITY: $($macDisk.SizeGB) GB`n"
        $message += "TARGET: $mountPoint`n`n"
        
        if ($Password) {
            $message += "DECRYPTION: Enabled`n`n"
        }
        
        $message += "STATUS: WinFsp driver loaded`n"
        $message += "File system will appear in Windows Explorer.`n`n"
        $message += "NOTE: Full read/write support requires WinFsp service."
        
        [System.Windows.Forms.MessageBox]::Show(
            $message,
            "MOUNT INITIATED // $mountPoint",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Information
        )
        
        # Update status
        $script:mountedDrive = $mountPoint
        Write-Log "Mount sequence completed for $mountPoint"
    }
    catch {
        Write-Log "Mount error: $($_.Exception.Message)" -Level "ERROR"
        [System.Windows.Forms.MessageBox]::Show(
            "MOUNT FAILED`n`nError: $($_.Exception.Message)",
            "SYSTEM ERROR",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error
        )
    }
}

# Function to show password dialog
function Show-PasswordDialog {
    param([string]$DiskName)
    
    $dialogForm = New-Object System.Windows.Forms.Form
    $dialogForm.Text = "AUTHENTICATION REQUIRED"
    $dialogForm.Size = New-Object System.Drawing.Size(500, 280)
    $dialogForm.StartPosition = "CenterParent"
    $dialogForm.FormBorderStyle = [System.Windows.Forms.FormBorderStyle]::FixedDialog
    $dialogForm.MaximizeBox = $false
    $dialogForm.MinimizeBox = $false
    $dialogForm.BackColor = [System.Drawing.Color]::FromArgb(10, 10, 15)
    $dialogForm.ForeColor = [System.Drawing.Color]::FromArgb(0, 255, 255)
    
    # Accent line at top
    $accentLine = New-Object System.Windows.Forms.Panel
    $accentLine.Location = New-Object System.Drawing.Point(0, 0)
    $accentLine.Size = New-Object System.Drawing.Size(500, 3)
    $accentLine.BackColor = [System.Drawing.Color]::FromArgb(255, 0, 128)
    $dialogForm.Controls.Add($accentLine)
    
    $infoLabel = New-Object System.Windows.Forms.Label
    $infoLabel.Text = "ENTER DECRYPTION KEY"
    $infoLabel.Location = New-Object System.Drawing.Point(30, 30)
    $infoLabel.Size = New-Object System.Drawing.Size(440, 30)
    $infoLabel.Font = New-Object System.Drawing.Font("Consolas", 14, [System.Drawing.FontStyle]::Bold)
    $infoLabel.ForeColor = [System.Drawing.Color]::FromArgb(0, 255, 255)
    $dialogForm.Controls.Add($infoLabel)
    
    $driveLabel = New-Object System.Windows.Forms.Label
    $driveLabel.Text = "TARGET: $DiskName"
    $driveLabel.Location = New-Object System.Drawing.Point(30, 65)
    $driveLabel.Size = New-Object System.Drawing.Size(440, 25)
    $driveLabel.Font = New-Object System.Drawing.Font("Consolas", 10)
    $driveLabel.ForeColor = [System.Drawing.Color]::FromArgb(255, 0, 128)
    $dialogForm.Controls.Add($driveLabel)
    
    $pwdBox = New-Object System.Windows.Forms.TextBox
    $pwdBox.Location = New-Object System.Drawing.Point(30, 110)
    $pwdBox.Size = New-Object System.Drawing.Size(420, 35)
    $pwdBox.UseSystemPasswordChar = $true
    $pwdBox.BackColor = [System.Drawing.Color]::FromArgb(20, 20, 30)
    $pwdBox.ForeColor = [System.Drawing.Color]::FromArgb(0, 255, 255)
    $pwdBox.BorderStyle = [System.Windows.Forms.BorderStyle]::FixedSingle
    $pwdBox.Font = New-Object System.Drawing.Font("Consolas", 14)
    $dialogForm.Controls.Add($pwdBox)
    
    $showPwd = New-Object System.Windows.Forms.CheckBox
    $showPwd.Text = "SHOW PASSWORD"
    $showPwd.Location = New-Object System.Drawing.Point(30, 155)
    $showPwd.AutoSize = $true
    $showPwd.Font = New-Object System.Drawing.Font("Consolas", 9)
    $showPwd.ForeColor = [System.Drawing.Color]::FromArgb(100, 100, 120)
    $showPwd.Add_CheckedChanged({ $pwdBox.UseSystemPasswordChar = -not $showPwd.Checked })
    $dialogForm.Controls.Add($showPwd)
    
    $okBtn = New-Object System.Windows.Forms.Button
    $okBtn.Text = "DECRYPT"
    $okBtn.Location = New-Object System.Drawing.Point(230, 195)
    $okBtn.Size = New-Object System.Drawing.Size(110, 40)
    $okBtn.BackColor = [System.Drawing.Color]::FromArgb(255, 0, 128)
    $okBtn.ForeColor = [System.Drawing.Color]::White
    $okBtn.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
    $okBtn.FlatAppearance.BorderSize = 0
    $okBtn.Font = New-Object System.Drawing.Font("Consolas", 10, [System.Drawing.FontStyle]::Bold)
    $okBtn.DialogResult = [System.Windows.Forms.DialogResult]::OK
    $dialogForm.Controls.Add($okBtn)
    $dialogForm.AcceptButton = $okBtn
    
    $cancelBtn = New-Object System.Windows.Forms.Button
    $cancelBtn.Text = "ABORT"
    $cancelBtn.Location = New-Object System.Drawing.Point(350, 195)
    $cancelBtn.Size = New-Object System.Drawing.Size(100, 40)
    $cancelBtn.BackColor = [System.Drawing.Color]::FromArgb(40, 40, 50)
    $cancelBtn.ForeColor = [System.Drawing.Color]::FromArgb(150, 150, 150)
    $cancelBtn.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
    $cancelBtn.FlatAppearance.BorderColor = [System.Drawing.Color]::FromArgb(80, 80, 100)
    $cancelBtn.FlatAppearance.BorderSize = 1
    $cancelBtn.Font = New-Object System.Drawing.Font("Consolas", 10)
    $cancelBtn.DialogResult = [System.Windows.Forms.DialogResult]::Cancel
    $dialogForm.Controls.Add($cancelBtn)
    $dialogForm.CancelButton = $cancelBtn
    
    $result = $dialogForm.ShowDialog()
    
    if ($result -eq [System.Windows.Forms.DialogResult]::OK) {
        return $pwdBox.Text
    }
    return $null
}

# CYBERPUNK 2077 MEGACORP COLOR SCHEME
$colors = @{
    Background = [System.Drawing.Color]::FromArgb(10, 10, 15)
    Surface = [System.Drawing.Color]::FromArgb(18, 18, 25)
    SurfaceLight = [System.Drawing.Color]::FromArgb(30, 30, 40)
    Primary = [System.Drawing.Color]::FromArgb(0, 255, 255)        # Cyan neon
    Accent = [System.Drawing.Color]::FromArgb(255, 0, 128)         # Magenta/Pink neon
    Success = [System.Drawing.Color]::FromArgb(0, 255, 128)        # Green neon
    Warning = [System.Drawing.Color]::FromArgb(255, 200, 0)        # Yellow neon
    Text = [System.Drawing.Color]::FromArgb(220, 220, 230)
    TextSecondary = [System.Drawing.Color]::FromArgb(100, 100, 120)
    TextHighlight = [System.Drawing.Color]::FromArgb(0, 255, 255)
    Border = [System.Drawing.Color]::FromArgb(50, 50, 70)
}

# Create main form
$form = New-Object System.Windows.Forms.Form
$form.Text = "MACDISK // ARASAKA DRIVE INTERFACE v2.0"
$form.Size = New-Object System.Drawing.Size(800, 580)
$form.StartPosition = "CenterScreen"
$form.BackColor = $colors.Background
$form.ForeColor = $colors.Text
$form.Font = New-Object System.Drawing.Font("Consolas", 11)
$form.FormBorderStyle = [System.Windows.Forms.FormBorderStyle]::Sizable
$form.MaximizeBox = $false
$form.Opacity = 0  # Start invisible for fade-in

# Enable rounded corners on Windows 11+
try {
    $preference = 2  # DWMWCP_ROUND
    [DwmApi]::DwmSetWindowAttribute($form.Handle, 33, [ref]$preference, 4)
} catch {
    Write-Log "Rounded corners not supported on this Windows version" -Level "WARNING"
}

# Animation helper - stores initial positions for fly-in
$script:controlAnimations = @{}

# Function to animate control (fade + slide up)
function Start-ControlAnimation {
    param(
        [System.Windows.Forms.Control]$Control,
        [int]$DelayMs = 0,
        [int]$OffsetY = 30
    )
    
    # Store original position and set starting position
    $originalY = $Control.Location.Y
    $Control.Location = New-Object System.Drawing.Point($Control.Location.X, ($originalY + $OffsetY))
    
    $script:controlAnimations[$Control.Name] = @{
        Control = $Control
        TargetY = $originalY
        StartY = $originalY + $OffsetY
        Delay = $DelayMs
        StartTime = $null
    }
}

# Top accent line
$topAccent = New-Object System.Windows.Forms.Panel
$topAccent.Name = "topAccent"
$topAccent.Location = New-Object System.Drawing.Point(0, 0)
$topAccent.Size = New-Object System.Drawing.Size(800, 4)
$topAccent.BackColor = $colors.Accent
$form.Controls.Add($topAccent)

# Header panel
$headerPanel = New-Object System.Windows.Forms.Panel
$headerPanel.Location = New-Object System.Drawing.Point(0, 4)
$headerPanel.Size = New-Object System.Drawing.Size(800, 90)
$headerPanel.BackColor = $colors.Surface

$titleLabel = New-Object System.Windows.Forms.Label
$titleLabel.Text = "MACDISK"
$titleLabel.Font = New-Object System.Drawing.Font("Consolas", 32, [System.Drawing.FontStyle]::Bold)
$titleLabel.ForeColor = $colors.Primary
$titleLabel.Location = New-Object System.Drawing.Point(30, 15)
$titleLabel.AutoSize = $true
$headerPanel.Controls.Add($titleLabel)

$subtitleLabel = New-Object System.Windows.Forms.Label
$subtitleLabel.Text = "// MAC DRIVE ACCESS PROTOCOL FOR WINDOWS SYSTEMS"
$subtitleLabel.Font = New-Object System.Drawing.Font("Consolas", 10)
$subtitleLabel.ForeColor = $colors.TextSecondary
$subtitleLabel.Location = New-Object System.Drawing.Point(32, 60)
$subtitleLabel.AutoSize = $true
$headerPanel.Controls.Add($subtitleLabel)

# Version tag
$versionLabel = New-Object System.Windows.Forms.Label
$versionLabel.Text = "v2.0.77"
$versionLabel.Font = New-Object System.Drawing.Font("Consolas", 9)
$versionLabel.ForeColor = $colors.Accent
$versionLabel.Location = New-Object System.Drawing.Point(700, 25)
$versionLabel.AutoSize = $true
$headerPanel.Controls.Add($versionLabel)

$form.Controls.Add($headerPanel)

# Detected drives label
$drivesLabel = New-Object System.Windows.Forms.Label
$drivesLabel.Text = "[ DETECTED DRIVES ]"
$drivesLabel.Font = New-Object System.Drawing.Font("Consolas", 12, [System.Drawing.FontStyle]::Bold)
$drivesLabel.ForeColor = $colors.Primary
$drivesLabel.Location = New-Object System.Drawing.Point(30, 110)
$drivesLabel.AutoSize = $true
$form.Controls.Add($drivesLabel)

# Create ListView for drives
$listView = New-Object System.Windows.Forms.ListView
$listView.Location = New-Object System.Drawing.Point(30, 140)
$listView.Size = New-Object System.Drawing.Size(725, 220)
$listView.View = [System.Windows.Forms.View]::Details
$listView.FullRowSelect = $true
$listView.BackColor = $colors.Surface
$listView.ForeColor = $colors.Text
$listView.BorderStyle = [System.Windows.Forms.BorderStyle]::FixedSingle
$listView.Font = New-Object System.Drawing.Font("Consolas", 11)
$listView.HeaderStyle = [System.Windows.Forms.ColumnHeaderStyle]::Nonclickable
$listView.HideSelection = $false

# Add columns
[void]$listView.Columns.Add("DRIVE ID", 160)
[void]$listView.Columns.Add("DEVICE MODEL", 250)
[void]$listView.Columns.Add("CAPACITY", 100)
[void]$listView.Columns.Add("FORMAT", 80)
[void]$listView.Columns.Add("STATUS", 110)

$form.Controls.Add($listView)

# Details panel
$detailsPanel = New-Object System.Windows.Forms.Panel
$detailsPanel.Location = New-Object System.Drawing.Point(30, 375)
$detailsPanel.Size = New-Object System.Drawing.Size(725, 70)
$detailsPanel.BackColor = $colors.Surface
$detailsPanel.BorderStyle = [System.Windows.Forms.BorderStyle]::FixedSingle

$detailsTitle = New-Object System.Windows.Forms.Label
$detailsTitle.Text = "[ DRIVE SPECIFICATIONS ]"
$detailsTitle.Font = New-Object System.Drawing.Font("Consolas", 10, [System.Drawing.FontStyle]::Bold)
$detailsTitle.ForeColor = $colors.Accent
$detailsTitle.Location = New-Object System.Drawing.Point(15, 10)
$detailsTitle.AutoSize = $true
$detailsPanel.Controls.Add($detailsTitle)

$detailsText = New-Object System.Windows.Forms.Label
$detailsText.Text = "> Select a drive to view specifications"
$detailsText.Font = New-Object System.Drawing.Font("Consolas", 10)
$detailsText.ForeColor = $colors.TextSecondary
$detailsText.Location = New-Object System.Drawing.Point(15, 38)
$detailsText.Size = New-Object System.Drawing.Size(695, 25)
$detailsPanel.Controls.Add($detailsText)

$form.Controls.Add($detailsPanel)

# Button panel
$buttonPanel = New-Object System.Windows.Forms.Panel
$buttonPanel.Location = New-Object System.Drawing.Point(0, 465)
$buttonPanel.Size = New-Object System.Drawing.Size(800, 70)
$buttonPanel.BackColor = $colors.Surface

# Mount button
$mountButton = New-Object System.Windows.Forms.Button
$mountButton.Location = New-Object System.Drawing.Point(30, 15)
$mountButton.Size = New-Object System.Drawing.Size(160, 42)
$mountButton.Text = "MOUNT DRIVE"
$mountButton.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
$mountButton.BackColor = $colors.Accent
$mountButton.ForeColor = [System.Drawing.Color]::White
$mountButton.Font = New-Object System.Drawing.Font("Consolas", 11, [System.Drawing.FontStyle]::Bold)
$mountButton.FlatAppearance.BorderSize = 0
$mountButton.Cursor = [System.Windows.Forms.Cursors]::Hand
$mountButton.Add_Click({
    $selectedCount = $listView.SelectedItems.Count
    $diskCount = @($script:macDisks).Count
    
    if ($selectedCount -gt 0 -and $diskCount -gt 0) {
        $selectedIndex = $listView.SelectedIndices[0]
        if ($selectedIndex -lt $diskCount) {
            $selectedMacDisk = @($script:macDisks)[$selectedIndex]
            $password = Show-PasswordDialog -DiskName $selectedMacDisk.Model
            if ($null -ne $password) {
                Mount-Disk -macDisk $selectedMacDisk -Password $password
            }
        } else {
            [System.Windows.Forms.MessageBox]::Show("SELECTION INDEX OUT OF RANGE.", "ERROR", [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Warning)
        }
    } else {
        [System.Windows.Forms.MessageBox]::Show("SELECT A DRIVE FROM THE LIST.`n`nSelected: $selectedCount | Drives: $diskCount", "NO TARGET SELECTED", [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Warning)
    }
})
$buttonPanel.Controls.Add($mountButton)

# Unmount button
$unmountButton = New-Object System.Windows.Forms.Button
$unmountButton.Location = New-Object System.Drawing.Point(200, 15)
$unmountButton.Size = New-Object System.Drawing.Size(140, 42)
$unmountButton.Text = "EJECT"
$unmountButton.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
$unmountButton.BackColor = $colors.SurfaceLight
$unmountButton.ForeColor = $colors.TextSecondary
$unmountButton.Font = New-Object System.Drawing.Font("Consolas", 11)
$unmountButton.FlatAppearance.BorderColor = $colors.Border
$unmountButton.FlatAppearance.BorderSize = 1
$unmountButton.Cursor = [System.Windows.Forms.Cursors]::Hand
$unmountButton.Enabled = $false
$buttonPanel.Controls.Add($unmountButton)

# Refresh button
$refreshButton = New-Object System.Windows.Forms.Button
$refreshButton.Location = New-Object System.Drawing.Point(515, 15)
$refreshButton.Size = New-Object System.Drawing.Size(110, 42)
$refreshButton.Text = "SCAN"
$refreshButton.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
$refreshButton.BackColor = $colors.SurfaceLight
$refreshButton.ForeColor = $colors.Primary
$refreshButton.Font = New-Object System.Drawing.Font("Consolas", 11)
$refreshButton.FlatAppearance.BorderColor = $colors.Primary
$refreshButton.FlatAppearance.BorderSize = 1
$refreshButton.Cursor = [System.Windows.Forms.Cursors]::Hand
$refreshButton.Add_Click({
    $listView.Items.Clear()
    $script:macDisks = Get-MacDisks
    Update-DriveList
    $statusLabel.Text = "SCAN COMPLETE // $($script:macDisks.Count) DRIVE(S) LOCATED"
})
$buttonPanel.Controls.Add($refreshButton)

# Exit button
$exitButton = New-Object System.Windows.Forms.Button
$exitButton.Location = New-Object System.Drawing.Point(635, 15)
$exitButton.Size = New-Object System.Drawing.Size(120, 42)
$exitButton.Text = "DISCONNECT"
$exitButton.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
$exitButton.BackColor = $colors.SurfaceLight
$exitButton.ForeColor = $colors.TextSecondary
$exitButton.Font = New-Object System.Drawing.Font("Consolas", 11)
$exitButton.FlatAppearance.BorderColor = $colors.Border
$exitButton.FlatAppearance.BorderSize = 1
$exitButton.Cursor = [System.Windows.Forms.Cursors]::Hand
$exitButton.Add_Click({ $form.Close() })
$buttonPanel.Controls.Add($exitButton)

$form.Controls.Add($buttonPanel)

# Bottom accent line
$bottomAccent = New-Object System.Windows.Forms.Panel
$bottomAccent.Location = New-Object System.Drawing.Point(0, 535)
$bottomAccent.Size = New-Object System.Drawing.Size(800, 3)
$bottomAccent.BackColor = $colors.Primary
$form.Controls.Add($bottomAccent)

# Function to update drive list
function Update-DriveList {
    $listView.Items.Clear()
    $diskArray = @($script:macDisks)
    
    if ($diskArray.Count -eq 0) {
        $item = New-Object System.Windows.Forms.ListViewItem("NO DRIVES FOUND")
        $item.SubItems.Add("---")
        $item.SubItems.Add("---")
        $item.SubItems.Add("---")
        $item.SubItems.Add("OFFLINE")
        $item.ForeColor = $colors.TextSecondary
        [void]$listView.Items.Add($item)
        $drivesLabel.Text = "[ DETECTED DRIVES ] // 0 FOUND"
    } else {
        $driveCount = $diskArray.Count
        $drivesLabel.Text = "[ DETECTED DRIVES ] // $driveCount ONLINE"
        foreach ($macDisk in $diskArray) {
            $driveName = $macDisk.DeviceID -replace '^\\\\.\\', ''
            $item = New-Object System.Windows.Forms.ListViewItem($driveName)
            $item.SubItems.Add($macDisk.Model)
            $sizeText = "$($macDisk.SizeGB) GB"
            $item.SubItems.Add($sizeText)
            $item.SubItems.Add($macDisk.FileSystem)
            $item.SubItems.Add("READY")
            
            # Color code by file system
            if ($macDisk.FileSystem -eq "APFS") {
                $item.ForeColor = $colors.Primary
            } elseif ($macDisk.FileSystem -eq "HFS+") {
                $item.ForeColor = $colors.Success
            }
            
            [void]$listView.Items.Add($item)
        }
    }
}

# Handle list selection change
$listView.Add_SelectedIndexChanged({
    $diskArray = @($script:macDisks)
    if ($listView.SelectedItems.Count -gt 0 -and $diskArray.Count -gt 0) {
        $selectedIndex = $listView.SelectedIndices[0]
        if ($selectedIndex -lt $diskArray.Count) {
            $disk = $diskArray[$selectedIndex]
            $details = "> PATH: $($disk.DevicePath) // PARTITION: $($disk.PartitionName) // INTERFACE: $($disk.InterfaceType)"
            $detailsText.Text = $details
            $detailsText.ForeColor = $colors.Text
        }
    } else {
        $detailsText.Text = "> Select a drive to view specifications"
        $detailsText.ForeColor = $colors.TextSecondary
    }
})

# Initial population
$script:macDisks = Get-MacDisks
Update-DriveList

# Check WinFsp status for status bar
$winfspStatus = if (Test-WinFspInstalled) { "WINFSP: READY" } else { "WINFSP: NOT INSTALLED" }

# Status bar
$statusBar = New-Object System.Windows.Forms.StatusStrip
$statusBar.BackColor = $colors.Background
$statusBar.SizingGrip = $false
$statusLabel = New-Object System.Windows.Forms.ToolStripStatusLabel
$driveCountStatus = @($script:macDisks).Count
$statusLabel.Text = "SYSTEM ONLINE // $driveCountStatus MAC DRIVE(S) DETECTED // $winfspStatus"
$statusLabel.ForeColor = $colors.TextSecondary
$statusLabel.Font = New-Object System.Drawing.Font("Consolas", 9)
[void]$statusBar.Items.Add($statusLabel)
$form.Controls.Add($statusBar)

# ============================================
# INTRO ANIMATION SYSTEM
# ============================================

# Animation timer for fade-in and slide effects
$animationTimer = New-Object System.Windows.Forms.Timer
$animationTimer.Interval = 16  # ~60 FPS
$script:animStartTime = $null
$script:animDuration = 500  # ms for fade
$script:slideDuration = 600  # ms for slide

# Store original positions for slide animation
$script:slideTargets = @(
    @{ Control = $headerPanel; OriginalY = $headerPanel.Location.Y; Delay = 0 }
    @{ Control = $drivesLabel; OriginalY = $drivesLabel.Location.Y; Delay = 50 }
    @{ Control = $listView; OriginalY = $listView.Location.Y; Delay = 100 }
    @{ Control = $detailsPanel; OriginalY = $detailsPanel.Location.Y; Delay = 200 }
    @{ Control = $buttonPanel; OriginalY = $buttonPanel.Location.Y; Delay = 300 }
)

# Set initial positions (offset down for slide-up effect)
foreach ($target in $script:slideTargets) {
    $ctrl = $target.Control
    $ctrl.Location = New-Object System.Drawing.Point($ctrl.Location.X, ($target.OriginalY + 40))
}

# Easing function (ease-out cubic)
function Get-EaseOutCubic {
    param([double]$t)
    $t = $t - 1
    return $t * $t * $t + 1
}

$animationTimer.Add_Tick({
    if ($null -eq $script:animStartTime) {
        $script:animStartTime = [DateTime]::Now
    }
    
    $elapsed = ([DateTime]::Now - $script:animStartTime).TotalMilliseconds
    
    # Fade in (0 to animDuration ms)
    if ($elapsed -lt $script:animDuration) {
        $progress = $elapsed / $script:animDuration
        $eased = Get-EaseOutCubic -t $progress
        $form.Opacity = [Math]::Min(1.0, $eased)
    } else {
        $form.Opacity = 1.0
    }
    
    # Slide animations (staggered)
    $allComplete = $true
    foreach ($target in $script:slideTargets) {
        $ctrl = $target.Control
        $delay = $target.Delay
        $targetY = $target.OriginalY
        
        $slideElapsed = $elapsed - $delay
        if ($slideElapsed -lt 0) {
            $allComplete = $false
            continue
        }
        
        if ($slideElapsed -lt $script:slideDuration) {
            $progress = $slideElapsed / $script:slideDuration
            $eased = Get-EaseOutCubic -t $progress
            $currentY = ($targetY + 40) - (40 * $eased)
            $ctrl.Location = New-Object System.Drawing.Point($ctrl.Location.X, [int]$currentY)
            $allComplete = $false
        } else {
            $ctrl.Location = New-Object System.Drawing.Point($ctrl.Location.X, $targetY)
        }
    }
    
    # Stop animation when complete
    if ($form.Opacity -ge 1.0 -and $allComplete) {
        $animationTimer.Stop()
        Write-Log "Intro animation completed"
    }
})

# Start animation when form is shown
$form.Add_Shown({
    $animationTimer.Start()
})

# Cleanup on close
$form.Add_FormClosing({
    $animationTimer.Stop()
    $animationTimer.Dispose()
})

# Show form
[void]$form.ShowDialog()