using System.Threading.Tasks;
using MacDisk.Core;

namespace MacDisc.Tests;

public class UnlockRetryPolicyTests
{
    [Fact]
    public async Task ExecuteAsync_WhenNativeAttemptSucceeds_ReturnsSuccessfulResult()
    {
        var policy = new UnlockRetryPolicy();
        var request = new UnlockRetryRequest
        {
            InitialPassword = "thane",
            NativeAttemptAsync = password => Task.FromResult(password == "thane" ? 0 : -2),
            ManagedFallbackAsync = _ => Task.FromResult(false)
        };

        UnlockRetryResult result = await policy.ExecuteAsync(request);

        Assert.True(result.Success);
        Assert.Equal("thane", result.FinalPassword);
        Assert.False(result.UsedManagedFallback);
        Assert.Equal(0, result.NativeCode);
        Assert.Equal("Native mount succeeded.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_WhenPasswordIsPromptedAndRetrySucceeds_ReturnsPromptedPassword()
    {
        var policy = new UnlockRetryPolicy();
        int attemptCount = 0;
        var request = new UnlockRetryRequest
        {
            InitialPassword = string.Empty,
            RequiresPassword = code => code == -4,
            RequestPasswordAsync = () => Task.FromResult<string?>("crown-key"),
            NativeAttemptAsync = password =>
            {
                attemptCount++;
                return Task.FromResult(attemptCount == 1 ? -4 : 0);
            },
            ManagedFallbackAsync = _ => Task.FromResult(false),
            AllowManagedFallbackAfterRetry = false,
            AllowManagedFallbackOnFailure = false
        };

        UnlockRetryResult result = await policy.ExecuteAsync(request);

        Assert.True(result.Success);
        Assert.Equal(2, attemptCount);
        Assert.Equal("crown-key", result.FinalPassword);
        Assert.False(result.UsedManagedFallback);
        Assert.Equal("Native mount succeeded after password retry.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_WhenNativeUnavailable_UsesManagedFallback()
    {
        var policy = new UnlockRetryPolicy();
        var request = new UnlockRetryRequest
        {
            InitialPassword = "",
            IsNativeUnavailableCode = code => code == -7,
            NativeAttemptAsync = _ => Task.FromResult(-7),
            ManagedFallbackAsync = _ => Task.FromResult(true)
        };

        UnlockRetryResult result = await policy.ExecuteAsync(request);

        Assert.True(result.Success);
        Assert.True(result.UsedManagedFallback);
        Assert.Equal(-7, result.NativeCode);
        Assert.Equal("Managed fallback succeeded.", result.Message);
    }
}