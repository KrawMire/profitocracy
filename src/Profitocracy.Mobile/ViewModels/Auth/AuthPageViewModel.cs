using Profitocracy.Core.Integrations;
using Profitocracy.Core.Persistence;
using Profitocracy.Mobile.Abstractions;
using Profitocracy.Mobile.Resources.Strings;
using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile.ViewModels.Auth;

internal enum PinResult { Pending, Invalid, Success }

public class AuthPageViewModel : BaseNotifyObject
{
    private readonly ISecurityProvider _securityProvider;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IBiometricAuth _biometricService;

    private string _hash = string.Empty;
    private string _pin = string.Empty;
    private static readonly Dictionary<string, int> ButtonNumbers = new()
    {
        { "Number1", 1 },
        { "Number2", 2 },
        { "Number3", 3 },
        { "Number4", 4 },
        { "Number5", 5 },
        { "Number6", 6 },
        { "Number7", 7 },
        { "Number8", 8 },
        { "Number9", 9 },
        { "Number0", 0 },
    };

    public AuthPageViewModel(
        ISecurityProvider securityProvider,
        ISettingsRepository settingsRepository,
        IBiometricAuth biometricService)
    {
        _securityProvider = securityProvider;
        _settingsRepository = settingsRepository;
        _biometricService = biometricService;
    }

    internal int Length { get; private set; }
    internal int Entered => _pin.Length;

    internal async Task<bool> Initialize()
    {
        var settings = await _settingsRepository.GetCurrentSettings();
        if (settings?.Authentication.PasswordHash is not { Length: > 0 } hash)
            throw new InvalidOperationException(AppResources.CommonError_GetSettings);

        var prefixed = hash is ['5' or '6', ':', ..];
        Length = prefixed ? hash[0] - '0' : 4;
        _hash = prefixed ? hash[2..] : hash;
        _pin = string.Empty;
        return settings.Authentication.IsBiometricAuthEnabled;
    }

    internal PinResult ProcessPin(string key)
    {
        if (key == "Delete")
        {
            if (_pin.Length > 0)
                _pin = _pin[..^1];
            return PinResult.Pending;
        }

        if (Length == 0 || !ButtonNumbers.TryGetValue(key, out var digit))
            return PinResult.Pending;

        _pin += (char)('0' + digit);
        if (_pin.Length < Length)
            return PinResult.Pending;

        var pin = _pin;
        _pin = string.Empty;
        return _securityProvider.ValidatePassword(pin, _hash) ? PinResult.Success : PinResult.Invalid;
    }

    internal async Task<BiometricResult> AuthenticateAsync(CancellationToken cancellationToken)
    {
        var settings = await _settingsRepository.GetCurrentSettings();

        if (settings?.Authentication.IsBiometricAuthEnabled != true)
            return BiometricResult.Failed;

        return await _biometricService.AuthenticateAsync(cancellationToken);
    }
}
