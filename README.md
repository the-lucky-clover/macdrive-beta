# MacDisk - Windows Native App for Mac Disk Support

MacDisk is an open-source Windows application that enables full read and write support for Mac HFS+ and APFS disks, including crash protection and support for SoftRAID and Apple RAID 0/1 volumes.

## Features

- Full read and write support for HFS+ and APFS file systems
- Crash protection with journaling and error recovery
- Support for SoftRAID and Apple RAID 0/1 volumes
- Native Windows GUI application
- Drives appear as normal drive letters in Windows File Explorer

## Prerequisites

- Windows 10 or later
- PowerShell 5.1 or later
- Administrative privileges for mounting disks

## Installation

### Option 1: MSI Installer (Recommended for Beginners)

1. Download the `MacDisk.msi` installer from the releases page.
2. Double-click the MSI file and follow the installation wizard.
3. Launch MacDisk from the Start menu.

### Option 2: Manual Installation

1. Clone or download the repository.
2. Ensure PowerShell execution policy allows scripts: `Set-ExecutionPolicy RemoteSigned`
3. Run `MacDisk.ps1` with administrative privileges.

## Usage

1. Launch MacDisk.
2. Select a disk from the list.
3. Click "Mount" to mount the disk as a drive letter.
4. Access the mounted drive in Windows File Explorer.
5. Click "Exit" to close the application.

## Compilation Instructions for Beginners

### Prerequisites for Compilation

- Windows 10 or later
- Visual Studio 2019 or later (Community Edition is free)
- .NET Framework 4.8 or later
- WiX Toolset (for MSI creation)

### Step-by-Step Compilation

1. **Install Visual Studio**:
   - Download from https://visualstudio.microsoft.com/
   - Select "Desktop development with C++" workload
   - Select ".NET desktop development" workload

2. **Install WiX Toolset**:
   - Download from https://wixtoolset.org/
   - Install the latest stable version

3. **Clone the Repository**:
   - Open Command Prompt or PowerShell
   - Run: `git clone https://github.com/yourusername/MacDisk.git`
   - Or download the ZIP and extract

4. **Open the Project**:
   - Navigate to the project folder
   - Open `MacDisk.sln` in Visual Studio

5. **Build the Solution**:
   - In Visual Studio, select "Release" configuration
   - Go to Build > Build Solution
   - Wait for compilation to complete

6. **Create MSI Installer**:
   - Open Command Prompt as Administrator
   - Navigate to the project folder
   - Run: `candle MacDisk.wxs`
   - Run: `light MacDisk.wixobj`
   - The MSI file will be created in the same folder

7. **Test the Application**:
   - Run the MSI installer
   - Launch the installed application

## Architecture

- **GUI**: PowerShell with Windows Forms
- **File System Drivers**: Based on open-source libraries (libhfs, apfs-fuse adapted)
- **Mounting**: Uses WinFsp for user-mode file system mounting
- **RAID Support**: Handles multiple disk volumes for RAID configurations

## Contributing

Contributions are welcome! Please fork the repository and submit pull requests.

## License

This project is licensed under the MIT License - see the LICENSE file for details.

## Disclaimer

This software is provided as-is. Use at your own risk. Always backup important data before using.