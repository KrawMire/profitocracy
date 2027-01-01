using Profitocracy.Core.Domain.Abstractions.Services;
using Profitocracy.Core.Persistence;
using Profitocracy.Mobile.Resources.Strings;
using Profitocracy.Mobile.Views.Auth;
using Profitocracy.Mobile.Views.Settings.Pages;

namespace Profitocracy.Mobile;

public partial class App : Application
{
    private readonly AppInit _appInit;
    private readonly IServiceProvider _serviceProvider;

    private AuthPage? _lockPage;
    private bool _isAuthenticationRequired;
    private Task<bool> _locking = Task.FromResult(true);

    public App(AppInit appInit, IServiceProvider serviceProvider)
    {
        InitializeComponent();

        _appInit = appInit;
        _serviceProvider = serviceProvider;
    }

    partial void ConfigureWindow(Window window);

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var newWindow = new Window(_appInit);

        _appInit.Initialized += async (_, args) =>
        {
            if (args.RequireAuthentication)
            {
                var authPage = _serviceProvider.GetRequiredService<AuthPage>();
                var isOpening = false;

                authPage.AuthPassed += async (_, _) =>
                {
                    // PIN and biometric checks can both succeed. Open the start page only once.
                    if (isOpening || newWindow.Page != authPage)
                        return;

                    isOpening = true;
                    try
                    {
                        await OpenStartPage(newWindow);
                    }
                    finally
                    {
                        isOpening = false;
                    }
                };

                newWindow.Page = authPage;
                return;
            }

            await OpenStartPage(newWindow);
        };

        ConfigureWindow(newWindow);

        return newWindow;
    }

    /// <summary>
    /// Opens the main screen unless the user needs to set up a first profile.
    /// </summary>
    private async Task OpenStartPage(Window window)
    {
        try
        {
            if (await EnsureCurrentProfile())
            {
                OpenShell(window);
                return;
            }

            var setupPage = _serviceProvider.GetRequiredService<EditProfilePage>();
            setupPage.StartSetup(() => OpenShell(window));
            window.Page = setupPage;
        }
        catch (Exception ex)
        {
            await window.Page!.DisplayAlertAsync("Critical error", ex.Message, "OK");
        }
    }

    private void OpenShell(Window window) => window.Page = _serviceProvider.GetRequiredService<AppShell>();

    /// <summary>
    /// Requests reauthentication if the device was locked or the app stayed in the background too long.
    /// </summary>
    internal void RequireAuthentication() => _isAuthenticationRequired = true;

    /// <summary>
    /// Shows the authentication page if <see cref="RequireAuthentication"/> was called.
    /// Call only while the app is active. Keep content hidden until this returns true.
    /// </summary>
    internal Task<bool> LockIfNeeded() => _locking.IsCompleted ? _locking = OpenLockPage() : _locking;

    private async Task<bool> OpenLockPage()
    {
        if (!_isAuthenticationRequired)
            return true;

        if (Windows.FirstOrDefault()?.Page is not { } page)
            return false;

        // Authentication is already on screen or handled by startup.
        if (page is AppInit or AuthPage || (_lockPage is not null && page.Navigation.ModalStack.Contains(_lockPage)))
        {
            _isAuthenticationRequired = false;
            return true;
        }

        try
        {
            var settings = await _serviceProvider.GetRequiredService<ISettingsRepository>().GetCurrentSettings()
                ?? throw new InvalidOperationException(AppResources.CommonError_GetSettings);

            if (settings.Authentication.IsAuthenticationEnabled)
            {
                var lockPage = _serviceProvider.GetRequiredService<AuthPage>();
                lockPage.AuthPassed += async (_, _) =>
                {
                    // PIN and biometric checks can both succeed. Close the page only once.
                    if (_lockPage != lockPage)
                        return;

                    _lockPage = null;
                    await lockPage.Navigation.PopModalAsync(false);
                };

                _lockPage = lockPage;
                await PresentLockPage(page, lockPage);
            }

            _isAuthenticationRequired = false;
            return true;
        }
        catch (Exception ex)
        {
            _lockPage = null;
            System.Diagnostics.Trace.TraceError("Could not lock the app: {0}", ex);
            return false;
        }
    }

    /// <summary>
    /// Selects the first saved profile if none is marked as current.
    /// </summary>
    /// <returns>False if there are no saved profiles.</returns>
    private async Task<bool> EnsureCurrentProfile()
    {
        var profileRepository = _serviceProvider.GetRequiredService<IProfileRepository>();

        if (await profileRepository.GetCurrentProfileId() is not null)
        {
            return true;
        }

        var profiles = await profileRepository.GetAllProfiles();

        if (profiles.Count == 0)
        {
            return false;
        }

        await _serviceProvider.GetRequiredService<IProfileService>().SetCurrentProfile(profiles[0].Id);

        return true;
    }
}
