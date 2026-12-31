using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile;

internal sealed class ScenePrivacy
{
    private int _prompts;
    private readonly AppLockPolicy _lockPolicy = new();
    private TaskCompletionSource? _activation;

    public int BackgroundGeneration { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsCovered { get; private set; } = true;

    public IDisposable BeginSystemPrompt()
    {
        _prompts++;
        return new Prompt(this, BackgroundGeneration);
    }

    public void ResignActivation()
    {
        IsActive = false;
        if (_prompts == 0)
            IsCovered = true;
    }

    public void EnterBackground(TimeSpan now)
    {
        IsActive = false;
        IsCovered = true;
        _lockPolicy.EnterBackground(now);
        BackgroundGeneration++;
        _prompts = 0;
    }

    public bool Activate(TimeSpan now)
    {
        IsActive = true;
        _activation?.TrySetResult();
        _activation = null;
        return _lockPolicy.RequiresAuthenticationOnResume(now);
    }

    public void Disconnect(TimeSpan now)
    {
        EnterBackground(now);
        _activation?.TrySetCanceled();
        _activation = null;
    }

    public async Task WaitUntilActiveAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        while (!IsActive)
        {
            _activation ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await _activation.Task.WaitAsync(cancellationToken);
        }
    }

    public void Reveal()
    {
        if (IsActive)
            IsCovered = false;
    }

    private sealed class Prompt(ScenePrivacy privacy, int generation) : IDisposable
    {
        public void Dispose()
        {
            // An interrupted prompt can finish after a new attempt has started.
            if (generation == privacy.BackgroundGeneration)
                privacy._prompts--;
        }
    }
}
