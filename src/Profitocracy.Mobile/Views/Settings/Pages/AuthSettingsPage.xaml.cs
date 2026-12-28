using Profitocracy.Mobile.Views.Auth;
using Profitocracy.Mobile.Resources.Strings;
using Profitocracy.Mobile.ViewModels.Auth;

namespace Profitocracy.Mobile.Views.Settings.Pages;

public partial class AuthSettingsPage
{
    private readonly AuthSettingsPageViewModel _viewModel;

    public AuthSettingsPage(AuthSettingsPageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    private void AuthSettingsPage_OnLoaded(object? sender, EventArgs e)
    {
        Loaded -= AuthSettingsPage_OnLoaded;
        ProcessAction(_viewModel.Initialize);
    }

    private void Protection_OnToggled(object? sender, ToggledEventArgs e)
    {
        if (!e.Value)
            _viewModel.IsEnabled = false;
        else if (!_viewModel.IsEnabled)
            OpenPinSetup();
    }

    private void ChangePin_OnClicked(object? sender, EventArgs e) => OpenPinSetup();

    private void OpenPinSetup()
    {
        ProcessAction(async () =>
        {
            var title = _viewModel.IsEnabled ? AppResources.AuthSettings_ChangePin : AppResources.AuthSettings_CreatePin;
            var page = new AuthPage(_viewModel.SetPin, title);
            page.Disappearing += (_, _) => Protection.IsToggled = _viewModel.IsEnabled;
            await Navigation.PushModalAsync(page);
        });
    }

    private void SaveButton_OnClicked(object? sender, EventArgs e)
    {
        ProcessAction(async () =>
        {
            await _viewModel.Save();
            await DisplayAlert(
                AppResources.AuthSettings_SavedAlert_Title,
                AppResources.AuthSettings_SavedAlert_Description,
                AppResources.AuthSettings_SavedAlert_Ok);
            await Navigation.PopAsync();
        });
    }
}
