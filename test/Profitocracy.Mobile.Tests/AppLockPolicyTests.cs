using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile.Tests;

public class AppLockPolicyTests
{
    private readonly AppLockPolicy _policy = new();

    [Theory]
    [InlineData(0, false)]
    [InlineData(59_999, false)]
    [InlineData(60_000, true)]
    [InlineData(60_001, true)]
    [InlineData(3_600_000, true)]
    public void OnlyTheLatestBackgroundIntervalCounts(int milliseconds, bool shouldLock)
    {
        var start = TimeSpan.FromDays(42);
        Assert.False(_policy.RequiresAuthenticationOnResume(start));
        _policy.EnterBackground(start);
        Assert.Equal(shouldLock, _policy.RequiresAuthenticationOnResume(start + TimeSpan.FromMilliseconds(milliseconds)));
        Assert.False(_policy.RequiresAuthenticationOnResume(start + TimeSpan.FromHours(2)));
    }

    [Fact]
    public void RepeatedBackgroundEventsDoNotRestartTheMinute()
    {
        _policy.EnterBackground(TimeSpan.Zero);
        _policy.EnterBackground(TimeSpan.FromSeconds(50));
        Assert.True(_policy.RequiresAuthenticationOnResume(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void ShortTripsDoNotAccumulate()
    {
        _policy.EnterBackground(TimeSpan.Zero);
        Assert.False(_policy.RequiresAuthenticationOnResume(TimeSpan.FromSeconds(40)));
        _policy.EnterBackground(TimeSpan.FromSeconds(50));
        Assert.False(_policy.RequiresAuthenticationOnResume(TimeSpan.FromSeconds(90)));
    }
}
