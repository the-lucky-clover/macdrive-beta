# Golden Master Harvest Manifest

## Target
- Master copy: `MacDisk/MacDisk.core`

## Harvest Sources
- `MacDisc.sln` (workspace-level active solution topology)
- `MacDisk.Main` (primary modern GUI + mount/transfer workflow)
- Legacy local copy files under `MacDisk/MacDisk.core`

## Harvested into Master

### UI/UX
- Upgraded `App.xaml` to merge shared styles from `GUI/Styles.xaml`
- Replaced `MainWindow.xaml` with advanced panelized UI from `MacDisk.Main/GUI/MainWindow.xaml`
- Replaced `MainWindow.xaml.cs` with detector/mounter workflow orchestration
- Added `MainWindow.Transfer.cs` for secure transfer flow and path-driven UI state
- Added `GUI/Styles.xaml`
- Added `GUI/Animations.cs`

### Core services
- Added `Core/DriveDetector.cs`
- Added `Core/MountManager.cs`
- Added `Core/MountSecurity.cs`
- Added `Core/SecureDataTransferService.cs`
- Added `Core/WindowsNameSanitizer.cs`
- Added `Core/AppLogger.cs`

### Project wiring
- Fixed `MacDisk.sln` project paths to local `MacDisk.App.csproj` and `MacDisk.Core.csproj`
- Fixed `MacDisk.App.csproj` project reference to `MacDisk.Core.csproj`
- Scoped `MacDisk.App.csproj` compile/page items explicitly to UI files
- Scoped `MacDisk.Core.csproj` compile items explicitly to `Core/*.cs`
- Added `System.Management` package in `MacDisk.Core.csproj` for WMI detector support

## Validation
- Build command: `dotnet build MacDisk.sln`
- Result: **succeeds**
- Current warnings: CA1416 platform warnings in `Core/DriveDetector.cs` (expected for WMI APIs on Windows)
