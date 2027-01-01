namespace Profitocracy.Mobile.Services.Security;

internal sealed class AppLockPolicy
{
    private TimeSpan? _leftAt;

    // Both timestamps must come from the same monotonic clock that includes device sleep.
    public void EnterBackground(TimeSpan now) => _leftAt ??= now;

    public bool RequiresAuthenticationOnResume(TimeSpan now)
    {
        var expired = _leftAt is { } leftAt && now - leftAt >= TimeSpan.FromMinutes(1);
        _leftAt = null;
        return expired;
    }
}
