using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile.Tests;

public class BiometricAuthTests
{
    private static (BiometricResult Result, bool LeftForeground) Shown(BiometricResult result) => (result, false);

    private static (BiometricResult Result, bool LeftForeground) Stale(BiometricResult result) => (result, true);

    [Fact]
    public async Task SuccessfulPromptUnlocksOnce()
    {
        var script = new Script(Shown(BiometricResult.Success));

        Assert.Equal(BiometricResult.Success, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(1, script.Shown);
    }

    [Fact]
    public async Task FailedPromptKeepsKeypadWithoutRetry()
    {
        var script = new Script(Shown(BiometricResult.Failed));

        Assert.Equal(BiometricResult.Failed, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(1, script.Shown);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UserCancelKeepsKeypadWithoutRetry(bool leftForeground)
    {
        var script = new Script((BiometricResult.Cancelled, leftForeground));

        Assert.Equal(BiometricResult.Cancelled, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(1, script.Shown);
    }

    [Fact]
    public async Task SystemInterruptionPromptsAgain()
    {
        var script = new Script(Shown(BiometricResult.Interrupted), Stale(BiometricResult.Interrupted), Shown(BiometricResult.Success));

        Assert.Equal(BiometricResult.Success, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(3, script.Shown);
    }

    [Fact]
    public async Task InterruptionsStopAtThreePrompts()
    {
        var script = new Script(Shown(BiometricResult.Interrupted));

        Assert.Equal(BiometricResult.Interrupted, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(3, script.Shown);
    }

    [Fact]
    public async Task SuccessFromBeforeBackgroundingDoesNotUnlock()
    {
        var script = new Script(Stale(BiometricResult.Success), Shown(BiometricResult.Cancelled));

        Assert.Equal(BiometricResult.Cancelled, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(2, script.Shown);
    }

    [Fact]
    public async Task FailureFromBeforeBackgroundingPromptsAgain()
    {
        var script = new Script(Stale(BiometricResult.Failed), Shown(BiometricResult.Success));

        Assert.Equal(BiometricResult.Success, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(2, script.Shown);
    }

    [Fact]
    public async Task RequestDuringPromptStartsNoSecondPrompt()
    {
        var release = new TaskCompletionSource<(BiometricResult Result, bool LeftForeground)>();
        var shown = 0;
        Task<(BiometricResult Result, bool LeftForeground)> Prompt(CancellationToken _)
        {
            shown++;
            return release.Task;
        }

        var first = BiometricAuth.AuthenticateAsync(Prompt, CancellationToken.None);
        var second = await BiometricAuth.AuthenticateAsync(Prompt, CancellationToken.None);
        release.SetResult(Shown(BiometricResult.Success));

        Assert.Equal(BiometricResult.Cancelled, second);
        Assert.Equal(BiometricResult.Success, await first);
        Assert.Equal(1, shown);
    }

    [Fact]
    public async Task ClosedPageCancelsPendingPromptAndAllowsNewRequests()
    {
        using var lifetime = new CancellationTokenSource();
        var pending = BiometricAuth.AuthenticateAsync(
            async token => { await Task.Delay(Timeout.Infinite, token); return Shown(BiometricResult.Success); },
            lifetime.Token);
        lifetime.Cancel();

        Assert.Equal(BiometricResult.Cancelled, await pending);

        var script = new Script(Shown(BiometricResult.Success));
        Assert.Equal(BiometricResult.Success, await BiometricAuth.AuthenticateAsync(script.Prompt, CancellationToken.None));
        Assert.Equal(1, script.Shown);
    }

    [Fact]
    public async Task FailureReportedAfterClosingThePageIsIgnored()
    {
        using var lifetime = new CancellationTokenSource();
        var result = await BiometricAuth.AuthenticateAsync(
            _ => { lifetime.Cancel(); return Task.FromResult(Shown(BiometricResult.Failed)); },
            lifetime.Token);

        Assert.Equal(BiometricResult.Cancelled, result);
    }

    [Fact]
    public async Task ClosedPageShowsNoPrompt()
    {
        using var lifetime = new CancellationTokenSource();
        lifetime.Cancel();
        var script = new Script(Shown(BiometricResult.Success));

        Assert.Equal(BiometricResult.Cancelled, await BiometricAuth.AuthenticateAsync(script.Prompt, lifetime.Token));
        Assert.Equal(0, script.Shown);
    }

    // Count each prompt and repeat the last result when the script runs out.
    private sealed class Script(params (BiometricResult Result, bool LeftForeground)[] outcomes)
    {
        public int Shown { get; private set; }

        public Task<(BiometricResult Result, bool LeftForeground)> Prompt(CancellationToken cancellationToken) =>
            Task.FromResult(outcomes[Math.Min(Shown++, outcomes.Length - 1)]);
    }
}
