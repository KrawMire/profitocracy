namespace Profitocracy.Mobile.Tests;

public class WindowPrivacyTests
{
    private readonly WindowPrivacy _privacy = new();

    public WindowPrivacyTests()
    {
        _privacy.Resume();
        _privacy.FocusChanged(true, false);
    }

    [Fact]
    public void SwipeBlursImmediatelyAndCancellingRestoresContent()
    {
        _privacy.FocusChanged(false, false);
        Assert.True(_privacy.IsHidden);
        Assert.True(_privacy.IsActive);

        _privacy.FocusChanged(true, false);
        Assert.False(_privacy.IsHidden);
    }

    [Fact]
    public void SwitchingToAnotherAppInSplitScreenKeepsContentVisible()
    {
        _privacy.FocusChanged(false, true);
        Assert.False(_privacy.IsHidden);
    }

    [Fact]
    public void FocusAloneCannotRevealAPausedApp()
    {
        _privacy.Pause();
        _privacy.FocusChanged(true, false);
        Assert.True(_privacy.IsHidden);

        _privacy.Resume();
        Assert.False(_privacy.IsHidden);
    }

    [Fact]
    public void BiometricResultBeforeFocusReturnsDoesNotFlashBlur()
    {
        using (_privacy.BeginPrompt())
        {
            _privacy.FocusChanged(false, false);
            Assert.False(_privacy.IsHidden);
        }

        _privacy.FocusChanged(false, false);
        Assert.False(_privacy.IsHidden);
        _privacy.FocusChanged(true, false);
        _privacy.FocusChanged(false, false);
        Assert.True(_privacy.IsHidden);
    }

    [Fact]
    public void ScreenshotProtectionLastsUntilTheLastPromptCloses()
    {
        var changes = new List<bool>();
        _privacy.PromptChanged += changes.Add;

        using (_privacy.BeginPrompt())
        {
            _privacy.BeginPrompt().Dispose();
            Assert.Equal(new[] { true }, changes);
        }

        Assert.Equal(new[] { true, false }, changes);
    }

    [Fact]
    public void PermissionPromptCanPauseTheAppWithoutObscuringIt()
    {
        using (_privacy.BeginPrompt())
        {
            _privacy.Pause();
            _privacy.Pause();
            _privacy.FocusChanged(false, false);
            Assert.False(_privacy.IsHidden);
            _privacy.Resume();
            _privacy.FocusChanged(true, false);
        }

        _privacy.Pause();
        Assert.True(_privacy.IsHidden);
    }

    [Fact]
    public void OnlyStoppingInvalidatesAPendingBiometricMatch()
    {
        using var prompt = _privacy.BeginPrompt();
        var generation = _privacy.BackgroundGeneration;
        _privacy.FocusChanged(false, false);
        _privacy.Pause();
        Assert.Equal(generation, _privacy.BackgroundGeneration);
        _privacy.Pause(stopped: true);
        _privacy.Resume();
        Assert.NotEqual(generation, _privacy.BackgroundGeneration);
    }

    [Fact]
    public void GoingHomeDuringAPromptHidesEvenAfterAPause()
    {
        using (_privacy.BeginPrompt())
        {
            _privacy.FocusChanged(false, false);
            _privacy.Pause();
            Assert.False(_privacy.IsHidden);
            _privacy.Pause(stopped: true);
            Assert.True(_privacy.IsHidden);
        }

        _privacy.FocusChanged(true, false);
        Assert.True(_privacy.IsHidden);
    }

    [Fact]
    public void PromptWithoutFocusChangeDoesNotSuppressTheNextSwipe()
    {
        _privacy.BeginPrompt().Dispose();
        _privacy.FocusChanged(false, false);
        Assert.True(_privacy.IsHidden);
    }
}
