using Profitocracy.Mobile.Abstractions;
using Profitocracy.Mobile.Services;
using Profitocracy.Mobile.ViewModels.Profiles;
using Profitocracy.Mobile.Views.Tour;

namespace Profitocracy.Mobile.Views.Settings.Pages;

public partial class EditProfilePage : BaseContentPage
{
    private readonly EditProfilePageViewModel _viewModel;
    private readonly BackupImportService _backupImportService;
    private Action? _setupCompleted;

    public EditProfilePage(EditProfilePageViewModel viewModel, BackupImportService backupImportService)
    {
        InitializeComponent();

        _backupImportService = backupImportService;

        _viewModel = viewModel;
        BindingContext = _viewModel;
        ProfileCurrencyPicker.ItemsSource = _viewModel.AvailableCurrencies;
    }

    public void AddProfileId(Guid profileId)
    {
        _viewModel.ProfileId = profileId;
    }

    /// <summary>
    /// During setup, users can preview the app or restore a backup.
    /// The close button stays hidden.
    /// </summary>
    /// <param name="completed">Called after the user creates or restores a profile.</param>
    public void StartSetup(Action completed)
    {
        _setupCompleted = completed;
        Header.IsCloseVisible = false;
        RestoreButton.IsVisible = true;
        TourButton.IsVisible = true;
    }

    private void Button_OnClicked(object? sender, EventArgs e)
    {
        ProcessAction(async () =>
        {
            Buttons.IsEnabled = false;

            try
            {
                await _viewModel.CreateProfile();

                if (_setupCompleted is null)
                {
                    await Navigation.PopModalAsync();
                }
                else
                {
                    _setupCompleted();
                }
            }
            finally
            {
                Buttons.IsEnabled = true;
            }
        });
    }

    private void RestoreButton_OnClicked(object? sender, EventArgs e)
    {
        ProcessAction(async () =>
        {
            Buttons.IsEnabled = false;

            try
            {
                if (await _backupImportService.PickAndImportAsync())
                {
                    _setupCompleted?.Invoke();
                }
            }
            finally
            {
                Buttons.IsEnabled = true;
            }
        });
    }

    private void TourButton_OnClicked(object? sender, EventArgs e)
        => ProcessAction(async () => await Navigation.PushModalAsync(new TourPage()));

    private void CloseButton_OnClicked(object? sender, EventArgs e)
    {
        ProcessAction(async () =>
        {
            await Navigation.PopModalAsync();
        });
    }

    private void EditProfilePage_OnLoaded(object? sender, EventArgs e)
    {
        // iOS fires Loaded again after the tour. Running setup twice would reset the selected currency.
        Loaded -= EditProfilePage_OnLoaded;

        ProcessAction(async () =>
        {
            await _viewModel.Initialize();
        });
    }
}
