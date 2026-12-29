using Profitocracy.Mobile.Views.Auth;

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

        _appInit.Initialized += (_, args) =>
        {
            if (args.RequireAuthentication)
            {
                var authPage = _serviceProvider.GetRequiredService<AuthPage>();

                authPage.AuthPassed += (_, _) =>
                {
                    // PIN and biometric checks can finish together. Only the first should open the shell.
                    if (newWindow.Page != authPage)
                        return;

                    var page = _serviceProvider.GetRequiredService<AppShell>();
                    newWindow.Page = page;
                };

                newWindow.Page = authPage;
                return;
            }

            var page = _serviceProvider.GetRequiredService<AppShell>();
            newWindow.Page = page;
        };

        return newWindow;
    }
}
