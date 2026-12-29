using Profitocracy.Core.Domain.Abstractions.Services;
using Profitocracy.Core.Persistence;
using Profitocracy.Mobile.Views.Auth;
using Profitocracy.Mobile.Views.Settings.Pages;

namespace Profitocracy.Mobile;

public partial class App : Application
{
    private readonly AppInit _appInit;
    private readonly IServiceProvider _serviceProvider;

    public App(AppInit appInit, IServiceProvider serviceProvider)
    {
        InitializeComponent();

        // Pages shrink above the keyboard instead of sliding under it,
        // so the save button of the transaction sheet stays above the number pad
        Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific.Application.UseWindowSoftInputModeAdjust(
            Current!.On<Microsoft.Maui.Controls.PlatformConfiguration.Android>(),
            Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific.WindowSoftInputModeAdjust.Resize);

        _appInit = appInit;
        _serviceProvider = serviceProvider;
    }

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
