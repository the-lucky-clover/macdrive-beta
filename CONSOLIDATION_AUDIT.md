# Consolidation Audit (MacDisk + iFloppy variants)

Date: 2026-03-09
Scope:

- d:\Dev\MacDisk\MacDisk.Main
- d:\Dev\MacDisk\older-versions
- d:\Dev\MacDisk\MacDisk (nested variant)
- d:\Dev\iFloppy

## Goal

Consolidate the strongest UX and operational behaviors from historical variants into the active MacDisk codebase, while documenting wins, misses, and refactor priorities.

## Hits (Features worth keeping)

- Advanced holographic/glass style system and animation cadence in `MacDisk.Main/GUI/Styles.xaml` and `MacDisk.Main/GUI/Animations.cs`.
- Secure transfer pipeline in `MacDisk.Main/Core/SecureDataTransferService.cs` (path validation, integrity verification, ADS/reparse safeguards).
- iFloppy-style operational resilience patterns in `iFloppy/MainWindow.xaml.cs`:
  - native-first flow
  - explicit fallback and retry behavior
  - user-guided recovery prompts
- Service abstraction patterns from iFloppy in `iFloppy/Services/*` (better unit-testability).
- Password UX details in `iFloppy/PasswordPromptDialog.xaml.cs` (reveal toggle, focused flow).

## Faults (Where variants regressed)

- Logic fragmentation across multiple `MainWindow.xaml.cs` implementations causing drift in behavior.
- Duplicate and incompatible drive scanning logic between variants.
- Mixed framework targets and solution structures slowing feature merge velocity.
- Inconsistent logger implementations and log formats across projects.
- Batch operations present in one variant but absent in another, creating UX inconsistency.

## First Consolidation Patch Applied

Implemented in active `MacDisk.Main`:

- Added batch action controls in `MacDisk.Main/GUI/MainWindow.xaml`:
  - `MOUNT ALL`
  - `DISMOUNT ALL`
- Added batch handlers in `MacDisk.Main/GUI/MainWindow.xaml.cs`:
  - `MountAllButton_Click`
  - `DismountAllButton_Click`
- Extended mount core API in `MacDisk.Main/Core/MountManager.cs`:
  - `GetActiveMountLetters()`
  - `UnmountAll()`

Outcome:

- Bulk mount/unmount workflow now exists in active MacDisk UI.
- Dismount-all logic is centralized in core manager instead of duplicated in UI logic.

## Next Consolidation Iterations (Recommended Order)

1. Extract a shared operation/retry policy from iFloppy native fallback flow into `MacDisk.Main/Core/UnlockRetryPolicy.cs`.
2. Introduce an interface-based drive operation layer in MacDisk (`IDriveOperationService`) and move UI code-behind logic into services.
3. Normalize drive detection into a shared core and remove duplicate scan implementations.
4. Introduce a unified logger contract and single file logger implementation shared by all components.
5. Port password prompt UX enhancements from iFloppy into MacDisk dialogs.

## Guardrails for Ongoing Merge Work

- Keep UI control names stable to avoid binding/event regressions.
- Add tests for mount fallback decisions and batch operation outcomes before deep refactors.
- Avoid touching unrelated legacy/archived folders unless intentionally harvesting code.
- Prefer additive migration (new service + adapter) before deleting old flows.
