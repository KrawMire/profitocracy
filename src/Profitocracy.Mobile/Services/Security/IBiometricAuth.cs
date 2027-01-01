namespace Profitocracy.Mobile.Services.Security;

public interface IBiometricAuth
{
    bool IsAvailable();
    Task<BiometricResult> AuthenticateAsync(CancellationToken cancellationToken);
}

public enum BiometricResult
{
    Cancelled,
    Failed,
    Success,
    Interrupted,
}
