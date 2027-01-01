namespace Profitocracy.Mobile;

internal sealed class WindowPrivacy
{
    private int _prompts;
    private bool _hasFocus = true;
    private bool _waitingForFocus;

    public bool IsActive { get; private set; }
    public bool IsHidden { get; private set; }
    public int BackgroundGeneration { get; private set; }

    private bool ShowingPrompt => _prompts > 0 || _waitingForFocus;

    public void FocusChanged(bool hasFocus, bool inMultiWindowMode)
    {
        _hasFocus = hasFocus;
        if (hasFocus)
            _waitingForFocus = false;

        if (!IsActive)
            return;

        if (hasFocus)
            IsHidden = false;
        else if (!inMultiWindowMode && !ShowingPrompt)
            IsHidden = true;
    }

    public void Resume()
    {
        IsActive = true;
        IsHidden = false;
    }

    public void Pause(bool stopped = false)
    {
        IsActive = false;
        if (stopped)
            BackgroundGeneration++;
        if (stopped || !ShowingPrompt)
            IsHidden = true;
    }

    public event Action<bool>? PromptChanged;

    public IDisposable BeginPrompt()
    {
        if (++_prompts == 1)
            PromptChanged?.Invoke(true);
        return new Prompt(this);
    }

    private sealed class Prompt(WindowPrivacy privacy) : IDisposable
    {
        public void Dispose()
        {
            if (--privacy._prompts != 0)
                return;

            // Android can deliver the result before the app regains focus.
            privacy._waitingForFocus = !privacy._hasFocus;
            privacy.PromptChanged?.Invoke(false);
        }
    }
}
