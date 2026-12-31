using LocalAuthentication;
using Profitocracy.Mobile.Resources.Strings;
using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile;

internal sealed partial class BiometricAuth : IBiometricAuth
{
    private const LAPolicy Policy = LAPolicy.DeviceOwnerAuthenticationWithBiometrics;

    public bool IsAvailable()
    {
        using var context = new LAContext();
        return context.CanEvaluatePolicy(Policy, out _);
    }

    public Task<BiometricResult> AuthenticateAsync(CancellationToken cancellationToken) =>
        AuthenticateAsync(ShowAsync, cancellationToken);

    private static async Task<(BiometricResult Result, bool LeftForeground)> ShowAsync(CancellationToken cancellationToken)
    {
        // iOS cancels a prompt shown while the app is inactive.
        await SceneDelegate.WaitUntilActiveAsync(cancellationToken);
        var generation = SceneDelegate.BackgroundGeneration;

        using var scope = SystemPrompt.Begin();
        // Use the app PIN as the fallback, not the device passcode.
        using var context = new LAContext { LocalizedFallbackTitle = string.Empty };
        using var cancellation = cancellationToken.Register(context.Invalidate);
        var (success, error) = await context.EvaluatePolicyAsync(Policy, AppResources.Auth_Biometric_Title!);

        var result = success ? BiometricResult.Success : (LAStatus)error!.Code switch
        {
            LAStatus.SystemCancel => BiometricResult.Interrupted,
            LAStatus.UserCancel or LAStatus.UserFallback or LAStatus.AppCancel => BiometricResult.Cancelled,
            _ => BiometricResult.Failed,
        };
        return (result, generation != SceneDelegate.BackgroundGeneration);
    }
}
