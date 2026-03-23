# MacDisk - Advanced Mac Disk Access for Windows

MacDisk is a high-performance, standalone Windows application designed to provide seamless access to Apple-formatted disks (APFS and HFS+) on Windows systems. It serves as a modern, feature-rich alternative to MacDrive, with quantifiable improvements in performance monitoring, automation, and user interface design.

## Key Features

- **Full APFS & HFS+ Support**: Read and write access to modern Apple file systems.
- **Modern Fluent UI**: A clean, Windows 11-optimized interface for intuitive disk management.
- **Integrated Benchmarking**: Built-in tools to measure real-time disk performance.
- **CLI for Automation**: Command-line tools for mounting and managing disks in automated workflows.
- **Proactive Health Monitoring**: S.M.A.R.T. data integration for disk health reporting.

## Project Structure

- **MacDisk.sln**: Main Visual Studio solution file.
- **MacDisk.App**: WPF application providing the graphical user interface.
- **MacDisk.Core**: Core library containing file system interfaces and disk service logic.

## Technical Architecture

MacDisk utilizes a modular architecture to ensure stability and extensibility:
- **User-Mode File System**: Leverages `DokanNet` (Dokan) or `WinFsp` to implement file system logic in user-space, avoiding the risks of kernel-mode drivers.
- **MVVM Pattern**: The GUI application follows the Model-View-ViewModel pattern for clean separation of concerns.
- **Plugin System**: Designed to support future file system versions and specialized RAID configurations through a common interface.

## Getting Started

1. Open `MacDisk.sln` in Visual Studio 2022 or later.
2. Restore NuGet packages.
3. Build the solution in `Debug` or `Release` configuration.
4. Run `MacDisk.App.exe` to start the disk manager.

*Note: For actual file system mounting, the Dokan or WinFsp driver must be installed on the host system.*
