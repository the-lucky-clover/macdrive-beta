# MacDisk - Windows Native App for Mac Disk Support

MacDisk is a Windows-native Mac volume utility focused on mounting HFS+ and APFS disks with a modern WPF shell, deterministic service-layer tests, and a Macbeth-inspired skull crest as the current product mark.

## Features

- Native WPF desktop application for Windows
- APFS and HFS+ driver layer under `src/MacDisk.Drivers`
- Secure transfer workflow with integrity verification and safer replace semantics
- Batch mount and dismount operations in the active `MacDisk.Main` UI
- Unit-tested core services for mount security and transfer logic

## Prerequisites

- Windows 10 or later
- .NET 8 SDK for local builds
- Administrative privileges for mounting disks
- WinFsp and any required mount helpers for real device access

## Installation

### Current Developer Build

1. Clone the repository.
2. Open `MacDisc.sln` in Visual Studio or VS Code.
3. Build with `dotnet build MacDisc.sln`.
4. Run the WPF app from `MacDisk.Main`.

## Usage

1. Launch MacDisk.
2. Select a detected volume from the active volumes panel.
3. Choose a drive letter override if needed.
4. Enter a FileVault key when prompted for encrypted volumes.
5. Mount the volume or use the batch mount and dismount controls.
6. Use the secure transfer panel for verified copy operations.

## Build Notes

- Main desktop app: `MacDisk.Main/MacDisk.csproj`
- Test project: `MacDisk.Tests/MacDisk.Tests.csproj`
- Driver library: `src/MacDisk.Drivers/MacDisk.Drivers.csproj`
- Native core experiments: `native/CMakeLists.txt`

Use the solution build if you want the active app and driver project together:

`dotnet build MacDisc.sln`

Run the test suite with:

`dotnet test MacDisk.Tests/MacDisk.Tests.csproj`

## Architecture

- GUI: WPF application in `MacDisk.Main`
- Core services: mount orchestration, retry policy, secure transfer, and logging in `MacDisk.Main/Core`
- Driver layer: managed APFS and HFS+ abstractions in `src/MacDisk.Drivers`
- Native experiments: C++ disk and mount components in `native`

## Contributing

Contributions are welcome! Please fork the repository and submit pull requests.

## License

This project is licensed under the MIT License - see the LICENSE file for details.

## Disclaimer

This software is provided as-is. Use at your own risk. Always backup important data before using.