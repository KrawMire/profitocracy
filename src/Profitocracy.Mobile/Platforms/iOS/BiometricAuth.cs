using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile;

internal sealed partial class BiometricAuth
{
    private const int MaxPrompts = 3;

    private static int _isPrompting;

    internal static async Task<BiometricResult> AuthenticateAsync(
        Func<CancellationToken, Task<(BiometricResult Result, bool LeftForeground)>> prompt,
        CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _isPrompting, 1, 0) != 0)
            return BiometricResult.Cancelled;

        try
        {
            for (var prompts = 1; ; prompts++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (result, leftForeground) = await prompt(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (result == BiometricResult.Cancelled)
                    return BiometricResult.Cancelled;

                // If the app went into the background during the prompt, discard the result.
                if (!leftForeground && result != BiometricResult.Interrupted)
                    return result;

                // iOS may cancel each retry while another system dialog is open.
                if (prompts == MaxPrompts)
                    return BiometricResult.Interrupted;
            }
        }
        catch (OperationCanceledException)
        {
            return BiometricResult.Cancelled;
        }
        finally
        {
            Interlocked.Exchange(ref _isPrompting, 0);
        }
    }
}
