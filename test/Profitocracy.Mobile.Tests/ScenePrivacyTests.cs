namespace Profitocracy.Mobile.Tests;

public class ScenePrivacyTests
{
    private readonly ScenePrivacy _scene = new();
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    [Fact]
    public void ColdStartStaysCoveredUntilContentIsReady()
    {
        Assert.True(_scene.IsCovered);
        Assert.False(_scene.Activate(TimeSpan.Zero));
        Assert.True(_scene.IsCovered);
        _scene.Reveal();
        Assert.False(_scene.IsCovered);
    }

    [Fact]
    public void CancelledSwipeCoversImmediatelyWithoutStartingTheLockPeriod()
    {
        OpenApp();
        _scene.ResignActivation();
        Assert.True(_scene.IsCovered);
        _scene.Reveal();
        Assert.True(_scene.IsCovered);
        Assert.False(_scene.Activate(Minute));
    }

    [Fact]
    public void PromptEndingBeforeActivationDoesNotFlashTheCover()
    {
        OpenApp();
        using (_scene.BeginSystemPrompt())
        {
            _scene.ResignActivation();
            Assert.False(_scene.IsCovered);
        }
        Assert.False(_scene.IsCovered);
        Assert.False(_scene.Activate(Minute));
        _scene.ResignActivation();
        Assert.True(_scene.IsCovered);
    }

    [Fact]
    public void BackgroundOverridesAPromptAndInvalidatesItsAttempt()
    {
        OpenApp();
        using var prompt = _scene.BeginSystemPrompt();
        var generation = _scene.BackgroundGeneration;
        _scene.ResignActivation();
        _scene.EnterBackground(Minute);
        Assert.True(_scene.IsCovered);
        Assert.NotEqual(generation, _scene.BackgroundGeneration);
        Assert.True(_scene.Activate(Minute + Minute));
        Assert.True(_scene.IsCovered);
    }

    [Fact]
    public void FinishingAnOldPromptDoesNotEndANewOne()
    {
        OpenApp();
        var old = _scene.BeginSystemPrompt();
        _scene.EnterBackground(TimeSpan.Zero);
        OpenApp();
        using var current = _scene.BeginSystemPrompt();
        old.Dispose();
        _scene.ResignActivation();
        Assert.False(_scene.IsCovered);
    }

    [Fact]
    public async Task DisconnectCancelsPendingAuthenticationWithoutRestartingTheTimer()
    {
        OpenApp();
        _scene.EnterBackground(TimeSpan.Zero);
        var pending = _scene.WaitUntilActiveAsync(CancellationToken.None);
        _scene.Disconnect(TimeSpan.FromSeconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.True(_scene.Activate(Minute));
    }

    [Fact]
    public async Task CancellingOneWaiterDoesNotPreventTheNextActivation()
    {
        using var cancellation = new CancellationTokenSource();
        var first = _scene.WaitUntilActiveAsync(cancellation.Token);
        var second = _scene.WaitUntilActiveAsync(CancellationToken.None);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.False(second.IsCompleted);
        OpenApp();
        await second.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(_scene.IsActive);
    }

    private void OpenApp()
    {
        _scene.Activate(TimeSpan.Zero);
        _scene.Reveal();
    }
}
