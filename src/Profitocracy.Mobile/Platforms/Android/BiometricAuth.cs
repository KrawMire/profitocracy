using AndroidX.Biometric;
using AndroidX.Core.Content;
using Profitocracy.Mobile.Resources.Strings;
using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile;

internal sealed class BiometricAuth : IBiometricAuth
{
    private const int Strength = BiometricManager.Authenticators.BiometricStrong;
    private bool _prompting;

    public bool IsAvailable() => Platform.CurrentActivity is MainActivity activity &&
        BiometricManager.From(activity).CanAuthenticate(Strength) == BiometricManager.BiometricSuccess;

    public async Task<BiometricResult> AuthenticateAsync(CancellationToken cancellationToken)
    {
        if (_prompting || cancellationToken.IsCancellationRequested || Platform.CurrentActivity is not MainActivity activity)
            return BiometricResult.Cancelled;

        using var builder = new BiometricPrompt.PromptInfo.Builder();
        builder.SetTitle(AppResources.Auth_Biometric_Title!);
        builder.SetSubtitle(AppInfo.Name);
        builder.SetDescription(AppResources.Auth_Biometric_Description!);
        builder.SetNegativeButtonText(AppResources.Auth_Biometric_NegativeText!);
        builder.SetAllowedAuthenticators(Strength);
        using var info = builder.Build();
        var callback = new Callback();
        using var prompt = new BiometricPrompt(activity, ContextCompat.GetMainExecutor(activity), callback);
        var generation = activity.BackgroundGeneration;
        using var scope = SystemPrompt.Begin();
        using var cancellation = cancellationToken.Register(prompt.CancelAuthentication);
        _prompting = true;
        try
        {
            prompt.Authenticate(info);
            var result = await callback.Completion.Task;
            if (cancellationToken.IsCancellationRequested)
                return BiometricResult.Cancelled;
            return generation == activity.BackgroundGeneration ? result : BiometricResult.Interrupted;
        }
        finally
        {
            _prompting = false;
        }
    }

    private sealed class Callback : BiometricPrompt.AuthenticationCallback
    {
        public TaskCompletionSource<BiometricResult> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult result) =>
            Completion.TrySetResult(BiometricResult.Success);

        public override void OnAuthenticationError(int errorCode, Java.Lang.ICharSequence errString) =>
            Completion.TrySetResult(errorCode switch
            {
                BiometricPrompt.ErrorNegativeButton or BiometricPrompt.ErrorUserCanceled => BiometricResult.Cancelled,
                BiometricPrompt.ErrorCanceled => BiometricResult.Interrupted,
                _ => BiometricResult.Failed,
            });
    }
}
