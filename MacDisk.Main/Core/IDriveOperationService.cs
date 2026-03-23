using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MacDisk.Core
{
    public interface IDriveOperationService
    {
        Task<DriveOperationResult> MountSelectedAsync(
            MacPartition partition,
            string preferredDriveLetter,
            string initialPassword,
            Func<Task<string?>> requestPasswordAsync);

        Task<BatchDriveOperationResult> MountAllAsync(
            IReadOnlyList<MacPartition> partitions,
            string sharedPassword,
            Func<MacPartition, Task<string?>> requestPasswordAsync,
            Action<int, int, string>? onProgress = null);

        Task<int> DismountAllAsync();
    }

    public sealed class DriveOperationResult
    {
        public bool Success { get; set; }
        public string DriveLetter { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public bool PasswordRequired { get; set; }
    }

    public sealed class BatchDriveOperationResult
    {
        public int Succeeded { get; set; }
        public int Failed { get; set; }
    }
}
