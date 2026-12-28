using Plugin.Maui.Biometric;
using Profitocracy.Core.Integrations;
using Profitocracy.Core.Persistence;
using Profitocracy.Mobile.Abstractions;
using Profitocracy.Mobile.Resources.Strings;

namespace Profitocracy.Mobile.ViewModels.Auth;

public class AuthSettingsPageViewModel : BaseNotifyObject
{
    private bool _isEnabled;
    private bool _isBiometricEnabled;
    private string? _pinHash;

    private readonly ISettingsRepository _settingsRepository;
    private readonly ISecurityProvider _securityProvider;
    private readonly IBiometric _biometricService;

    public AuthSettingsPageViewModel(
        ISettingsRepository settingsRepository,
        ISecurityProvider securityProvider,
        IBiometric biometricService)
    {
        _settingsRepository = settingsRepository;
        _securityProvider = securityProvider;
        _biometricService = biometricService;
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    public bool IsBiometricEnabled
    {
        get => _isBiometricEnabled;
        set => SetProperty(ref _isBiometricEnabled, value);
    }

    internal void SetPin(string pin)
    {
        if (pin.Length is not (4 or 6) || !pin.All(char.IsAsciiDigit))
            throw new ArgumentException(AppResources.AuthSettings_Error_PassCodeFormat);

        var hash = _securityProvider.HashPassword(pin);
        // Older versions read four-digit PIN hashes without a length prefix.
        _pinHash = pin.Length == 4 ? hash : $"{pin.Length}:{hash}";
        IsEnabled = true;
    }

    public async Task Initialize()
    {
        var settings = await _settingsRepository.GetCurrentSettings();

        if (settings is null)
        {
            throw new Exception(AppResources.CommonError_GetSettings);
        }

        _pinHash = settings.Authentication.PasswordHash;
        IsEnabled = settings.Authentication.IsAuthenticationEnabled;
        IsBiometricEnabled = settings.Authentication.IsBiometricAuthEnabled;
    }

    public async Task Save()
    {
        var settings = await _settingsRepository.GetCurrentSettings();

        if (settings is null)
        {
            throw new Exception(AppResources.CommonError_GetSettings);
        }

        if (IsEnabled)
        {
            if (string.IsNullOrEmpty(_pinHash))
                throw new InvalidOperationException(AppResources.AuthSettings_Error_PassCodeFormat);

            settings.EnableAuthentication(IsBiometricEnabled, _pinHash);
        }
        else
        {
            settings.DisableAuthentication();
        }

        if (settings.Authentication.IsBiometricAuthEnabled)
        {
            if (!_biometricService.IsPlatformSupported)
            {
                IsBiometricEnabled = false;
                throw new NotSupportedException(AppResources.AuthSettings_BiometricNotSupported);
            }

            var bioStatus = await _biometricService.GetAuthenticationStatusAsync();

            if (bioStatus != BiometricHwStatus.Success)
            {
                IsBiometricEnabled = false;
                throw new NotSupportedException(AppResources.AuthSettings_BiometricNotSupported);
            }
        }

        await _settingsRepository.CreateOrUpdate(settings);
    }
}
