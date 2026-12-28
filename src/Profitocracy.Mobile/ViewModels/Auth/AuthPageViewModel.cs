using Plugin.Maui.Biometric;
using Profitocracy.Core.Integrations;
using Profitocracy.Core.Persistence;
using Profitocracy.Mobile.Abstractions;
using Profitocracy.Mobile.Resources.Strings;

namespace Profitocracy.Mobile.ViewModels.Auth;

public class AuthPageViewModel : BaseNotifyObject
{
    private readonly ISecurityProvider _securityProvider;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IBiometric _biometricService;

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
        { "Delete", -1 },
        { "BiometricAuth", -2 },
    };

    public AuthPageViewModel(
        ISecurityProvider securityProvider,
        ISettingsRepository settingsRepository,
        IBiometric biometricService)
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

    public async ValueTask<int> ProcessButton(string buttonNumber)
    {
        var numExists = ButtonNumbers.TryGetValue(buttonNumber, out var digit);

        if (!numExists)
        {
            return -1;
        }

        switch (digit)
        {
            case -1:
                if (_pin.Length > 0)
                    _pin = _pin[..^1];
                return -1;
            case -2:
                return await ValidateBiometricAsync();
        }

        if (Length == 0)
            return -1;

        _pin += (char)('0' + digit);
        if (_pin.Length < Length)
            return -1;

        var pin = _pin;
        _pin = string.Empty;
        return _securityProvider.ValidatePassword(pin, _hash) ? 1 : 0;
    }

    private async Task<int> ValidateBiometricAsync()
    {
        var settings = await _settingsRepository.GetCurrentSettings();

        if (settings?.Authentication.IsBiometricAuthEnabled != true)
        {
            return -2;
        }

        var authRequest = new AuthenticationRequest
        {
            AllowPasswordAuth = false,
            AuthStrength = AuthenticatorStrength.Strong,
            Title = AppResources.Auth_Biometric_Title,
            Description = AppResources.Auth_Biometric_Description,
            NegativeText = AppResources.Auth_Biometric_NegativeText,
            Subtitle = AppResources.Auth_Biometric_Subtitle,
        };

        var response = await _biometricService.AuthenticateAsync(authRequest, CancellationToken.None);

        return response.Status switch
        {
            BiometricResponseStatus.Failure => -2,
            BiometricResponseStatus.Success => 1,
            _ => 0,
        };
    }
}
