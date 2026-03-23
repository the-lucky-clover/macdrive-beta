using System;
using System.Threading.Tasks;

namespace MacDisk.Core
{
    public sealed class UnlockRetryPolicy
    {
        public async Task<UnlockRetryResult> ExecuteAsync(UnlockRetryRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            string password = request.InitialPassword ?? string.Empty;
            int nativeCode = await request.NativeAttemptAsync(password);

            if (nativeCode == 0)
            {
                return UnlockRetryResult.Success(password, nativeCode, false, "Native mount succeeded.");
            }

            if (request.IsNativeUnavailableCode(nativeCode))
            {
                bool fallbackOk = await request.ManagedFallbackAsync(password);
                return fallbackOk
                    ? UnlockRetryResult.Success(password, nativeCode, true, "Managed fallback succeeded.")
                    : UnlockRetryResult.Failure(password, nativeCode, true, "Managed fallback failed.");
            }

            bool canPromptRetry = request.RequiresPassword(nativeCode)
                && string.IsNullOrWhiteSpace(password)
                && request.RequestPasswordAsync != null;

            if (canPromptRetry)
            {
                string? promptedPassword = await request.RequestPasswordAsync();
                if (!string.IsNullOrWhiteSpace(promptedPassword))
                {
                    password = promptedPassword;
                    int retryCode = await request.NativeAttemptAsync(password);
                    if (retryCode == 0)
                    {
                        return UnlockRetryResult.Success(password, retryCode, false, "Native mount succeeded after password retry.");
                    }

                    if (request.AllowManagedFallbackAfterRetry)
                    {
                        bool retryFallbackOk = await request.ManagedFallbackAsync(password);
                        return retryFallbackOk
                            ? UnlockRetryResult.Success(password, retryCode, true, "Managed fallback succeeded after retry.")
                            : UnlockRetryResult.Failure(password, retryCode, true, "Managed fallback failed after retry.");
                    }

                    return UnlockRetryResult.Failure(password, retryCode, false, "Native mount failed after password retry.");
                }
            }

            if (request.AllowManagedFallbackOnFailure)
            {
                bool fallbackOk = await request.ManagedFallbackAsync(password);
                return fallbackOk
                    ? UnlockRetryResult.Success(password, nativeCode, true, "Managed fallback succeeded after native failure.")
                    : UnlockRetryResult.Failure(password, nativeCode, true, "Managed fallback failed after native failure.");
            }

            return UnlockRetryResult.Failure(password, nativeCode, false, "Native mount failed.");
        }
    }

    public sealed class UnlockRetryRequest
    {
        public Func<string, Task<int>> NativeAttemptAsync { get; set; } = _ => Task.FromResult(-1);
        public Func<string, Task<bool>> ManagedFallbackAsync { get; set; } = _ => Task.FromResult(false);
        public Func<Task<string?>>? RequestPasswordAsync { get; set; }
        public Func<int, bool> IsNativeUnavailableCode { get; set; } = code => code == -2147024894 || code == -1 || code == -7;
        public Func<int, bool> RequiresPassword { get; set; } = code => code == -4;
        public bool AllowManagedFallbackOnFailure { get; set; } = true;
        public bool AllowManagedFallbackAfterRetry { get; set; } = true;
        public string? InitialPassword { get; set; }
    }

    public sealed class UnlockRetryResult
    {
        public bool Success { get; private set; }
        public int NativeCode { get; private set; }
        public bool UsedManagedFallback { get; private set; }
        public string FinalPassword { get; private set; } = string.Empty;
        public string Message { get; private set; } = string.Empty;

        public static UnlockRetryResult Success(string password, int nativeCode, bool usedFallback, string message)
        {
            return new UnlockRetryResult
            {
                Success = true,
                NativeCode = nativeCode,
                UsedManagedFallback = usedFallback,
                FinalPassword = password ?? string.Empty,
                Message = message
            };
        }

        public static UnlockRetryResult Failure(string password, int nativeCode, bool usedFallback, string message)
        {
            return new UnlockRetryResult
            {
                Success = false,
                NativeCode = nativeCode,
                UsedManagedFallback = usedFallback,
                FinalPassword = password ?? string.Empty,
                Message = message
            };
        }
    }
}
