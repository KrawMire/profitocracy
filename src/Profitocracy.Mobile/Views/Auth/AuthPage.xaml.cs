using Profitocracy.Mobile.Abstractions;
using Profitocracy.Mobile.Resources.Strings;
using Profitocracy.Mobile.Services.Security;
using Profitocracy.Mobile.ViewModels.Auth;

namespace Profitocracy.Mobile.Views.Auth;

public partial class AuthPage : BaseContentPage
{
    private const int ShortPin = 4;
    private const int LongPin = 6;

    private readonly AuthPageViewModel? _viewModel;
    private readonly CancellationToken _lifetime = default;
    private readonly Action<string>? _setPin;
    private readonly string _setupTitle = string.Empty;
    private string _typed = string.Empty;
    private string? _firstPin;
    private bool _isSubmitting;

    public AuthPage(AuthPageViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;

        Loaded += AuthPage_OnLoaded;
        // Cancel pending biometric prompts when the page closes.
        var lifetime = new CancellationTokenSource();
        _lifetime = lifetime.Token;
        Unloaded += OnUnloaded;
        void OnUnloaded(object? sender, EventArgs args)
        {
            Unloaded -= OnUnloaded;
            lifetime.Cancel();
            lifetime.Dispose();
        }
    }

    private void AuthPage_OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= AuthPage_OnLoaded;
        ProcessAction(async () =>
        {
            BiometricButton.IsVisible = await _viewModel!.Initialize();

            if (BiometricButton.IsVisible && IsLoaded)
                await AskBiometricsAsync(automatic: true);
        });
    }

    private async Task AskBiometricsAsync(bool automatic)
    {
        var result = await _viewModel!.AuthenticateAsync(_lifetime);
        if (_lifetime.IsCancellationRequested)
            return;

        if (result == BiometricResult.Success)
            AuthPassed.Invoke(this, EventArgs.Empty);
        else if (!automatic && result == BiometricResult.Failed)
            await DisplayAlertAsync(
                AppResources.Auth_InvalidBiometricAlert_Title,
                AppResources.Auth_InvalidBiometricAlert_Description,
                AppResources.Auth_InvalidBiometricAlert_Ok);
    }

    internal AuthPage(Action<string> setPin, string title)
    {
        InitializeComponent();
        _setPin = setPin;
        _setupTitle = title;
        Cancel.IsVisible = true;
        NextRow.IsVisible = true;
        StartSetup();
    }

    private void StartSetup()
    {
        ResetPinInput();
        ShowHint(AppResources.AuthSettings_Error_PassCodeFormat, "InkSoft");
    }

    private void ResetPinInput()
    {
        _typed = string.Empty;
        _firstPin = null;
        Heading.Text = _setupTitle;
        ShowDigits();
    }

    private void ShowHint(string? text, string color)
    {
        Hint.Text = text;
        Hint.SetAppThemeColor(Label.TextColorProperty,
            (Color)Application.Current!.Resources[color],
            (Color)Application.Current.Resources["Dark" + color]);
    }

    private void Cancel_OnClicked(object? sender, EventArgs e)
    {
        _typed = string.Empty;
        ProcessAction(async () => await Navigation.PopModalAsync());
    }

    private void ShowDigits()
    {
        var entered = _viewModel?.Entered ?? _typed.Length;
        while (Digits.Count > entered)
            Digits.RemoveAt(Digits.Count - 1);

        while (Digits.Count < entered)
        {
            var dot = new BoxView
            {
                WidthRequest = 16,
                HeightRequest = 16,
                CornerRadius = 8,
                Scale = 0.3,
                BackgroundColor = Colors.Transparent
            };
            dot.SetAppThemeColor(BoxView.ColorProperty,
                (Color)Application.Current!.Resources["NoteGreen"],
                (Color)Application.Current.Resources["Chartreuse"]);
            Digits.Add(dot);
            _ = dot.ScaleToAsync(1, 150, Easing.SpringOut);
        }

        // After four digits, the user can tap Next or enter two more.
        Next.IsVisible = !_isSubmitting && _firstPin == null && _typed.Length == ShortPin;
    }

    private async Task EnterPinAsync(string key)
    {
        if (_isSubmitting)
            return;

        if (key == "Delete")
        {
            if (_typed.Length > 0)
                _typed = _typed[..^1];
            else if (_firstPin != null)
            {
                StartSetup();
                return;
            }
        }
        else
        {
            _typed += key[^1];
        }

        ShowDigits();
        if (_typed.Length == (_firstPin?.Length ?? LongPin))
            await SubmitPinAsync();
    }

    private void Next_OnClicked(object? sender, EventArgs e) => ProcessAction(SubmitPinAsync);

    private async Task SubmitPinAsync()
    {
        if (_isSubmitting)
            return;

        _isSubmitting = true;
        try
        {
            // Wait for the last dot to finish animating. Cancel clears _typed during the delay.
            await Task.Delay(150);
            if (_typed.Length == 0)
                return;

            if (_firstPin == null)
            {
                _firstPin = _typed;
                _typed = string.Empty;
                Heading.Text = AppResources.AuthSettings_ConfirmPin;
                Hint.Text = string.Empty;
                ShowDigits();
                SemanticScreenReader.Announce(AppResources.AuthSettings_ConfirmPin!);
            }
            else if (_firstPin == _typed)
            {
                _setPin!(_typed);
                await Navigation.PopModalAsync();
                return;
            }
            else
            {
                Vibrate(HapticFeedbackType.LongPress);
                ShowHint(AppResources.AuthSettings_PinMismatch, "OverText");
                SemanticScreenReader.Announce(Hint.Text);
                foreach (var x in new[] { -12, 12, -8, 8, 0 })
                    await Digits.TranslateToAsync(x, 0, 50);

                ResetPinInput();
            }
        }
        finally
        {
            _isSubmitting = false;
        }
    }

    private static void Vibrate(HapticFeedbackType type)
    {
        if (HapticFeedback.Default.IsSupported)
            HapticFeedback.Default.Perform(type);
    }

    public event EventHandler<EventArgs> AuthPassed = null!;

    // Back must not dismiss the lock screen and expose the page underneath.
    protected override bool OnBackButtonPressed() =>
        (_viewModel != null && Navigation.ModalStack.Contains(this)) || base.OnBackButtonPressed();

    private void AuthKey_OnClicked(object? sender, EventArgs e)
    {
        ProcessAction(async () =>
        {
            if (sender is not Button button)
            {
                return;
            }

            Vibrate(HapticFeedbackType.Click);

            var name = button.AutomationId;
            if (_viewModel == null)
            {
                await EnterPinAsync(name);
                return;
            }

            if (button == BiometricButton)
            {
                await AskBiometricsAsync(automatic: false);
                return;
            }

            var result = _viewModel.ProcessPin(name);
            ShowDigits();

            switch (result)
            {
                case PinResult.Invalid:
                    await DisplayAlertAsync(
                        AppResources.Auth_InvalidPasswordAlert_Title,
                        AppResources.Auth_InvalidPasswordAlert_Description,
                        AppResources.Auth_InvalidPasswordAlert_Ok);
                    break;
                case PinResult.Success:
                    AuthPassed.Invoke(this, EventArgs.Empty);
                    break;
            }
        });
    }
}
