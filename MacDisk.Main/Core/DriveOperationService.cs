using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MacDisk.Core.Logging;

namespace MacDisk.Core
{
    public sealed class DriveOperationService : IDriveOperationService
    {
        private readonly MountManager _mountManager;
        private readonly UnlockRetryPolicy _retryPolicy;
        private readonly IAppLogger _logger;

        public DriveOperationService(MountManager mountManager, UnlockRetryPolicy retryPolicy, IAppLogger logger)
        {
            _mountManager = mountManager;
            _retryPolicy = retryPolicy;
            _logger = logger;
        }

        public async Task<DriveOperationResult> MountSelectedAsync(
            MacPartition partition,
            string preferredDriveLetter,
            string initialPassword,
            Func<Task<string?>> requestPasswordAsync)
        {
            if (partition == null)
            {
                return new DriveOperationResult { Success = false, Message = "No partition selected." };
            }

            string selectedLetter = preferredDriveLetter ?? string.Empty;
            string mountedLetter = string.Empty;

            var policyRequest = new UnlockRetryRequest
            {
                InitialPassword = initialPassword,
                RequestPasswordAsync = requestPasswordAsync,
                RequiresPassword = code => code == -4 || partition.IsEncrypted,
                NativeAttemptAsync = password =>
                {
                    bool mounted = _mountManager.MountAuto(partition, password, out string letter, selectedLetter);
                    if (mounted)
                    {
                        mountedLetter = letter;
                        return Task.FromResult(0);
                    }

                    if (partition.IsEncrypted && string.IsNullOrWhiteSpace(password))
                    {
                        return Task.FromResult(-4);
                    }

                    return Task.FromResult(-2);
                },
                ManagedFallbackAsync = _ => Task.FromResult(false),
                AllowManagedFallbackOnFailure = false,
                AllowManagedFallbackAfterRetry = false
            };

            UnlockRetryResult result = await _retryPolicy.ExecuteAsync(policyRequest);

            if (result.Success)
            {
                _logger.Log("DriveOperationService", $"Mounted '{partition.Name}' at {mountedLetter}:\\");
                return new DriveOperationResult
                {
                    Success = true,
                    DriveLetter = mountedLetter,
                    Message = result.Message,
                    PasswordRequired = false
                };
            }

            bool passwordRequired = result.NativeCode == -4;
            _logger.Log("DriveOperationService", $"Mount failed for '{partition.Name}'. Code={result.NativeCode}; Msg={result.Message}");
            return new DriveOperationResult
            {
                Success = false,
                DriveLetter = string.Empty,
                Message = result.Message,
                PasswordRequired = passwordRequired
            };
        }

        public async Task<BatchDriveOperationResult> MountAllAsync(
            IReadOnlyList<MacPartition> partitions,
            string sharedPassword,
            Func<MacPartition, Task<string?>> requestPasswordAsync,
            Action<int, int, string>? onProgress = null)
        {
            var result = new BatchDriveOperationResult();
            if (partitions == null || partitions.Count == 0)
            {
                return result;
            }

            List<MacPartition> mountable = partitions.Where(p => p != null).ToList();
            int total = mountable.Count;

            for (int i = 0; i < total; i++)
            {
                MacPartition partition = mountable[i];
                onProgress?.Invoke(i + 1, total, partition.Name);

                string password = sharedPassword;
                if (partition.IsEncrypted && string.IsNullOrWhiteSpace(password))
                {
                    string? prompted = await requestPasswordAsync(partition);
                    if (string.IsNullOrWhiteSpace(prompted))
                    {
                        result.Failed++;
                        continue;
                    }

                    password = prompted;
                }

                DriveOperationResult mountResult = await MountSelectedAsync(partition, string.Empty, password, () => requestPasswordAsync(partition));
                if (mountResult.Success)
                {
                    result.Succeeded++;
                }
                else
                {
                    result.Failed++;
                }
            }

            return result;
        }

        public Task<int> DismountAllAsync()
        {
            return Task.FromResult(_mountManager.UnmountAll());
        }
    }
}
