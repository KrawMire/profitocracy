using Profitocracy.Mobile.Abstractions;
using Profitocracy.Mobile.Resources.Strings;
using Profitocracy.Mobile.Views.Shared.Controls;

namespace Profitocracy.Mobile.Views.Tour;

public sealed record TourSlide(string Icon, string Title, string Text);

/// <summary>
/// Introduces the app before the user creates a profile.
/// </summary>
public partial class TourPage : BaseContentPage
{
    private readonly TourSlide[] _slides =
    [
        new(Icons.Coins, AppResources.Home_BudgetSplit!, AppResources.Settings_BudgetSplitInfo!),
        new(Icons.Plus, AppResources.NewTransaction_Title!, AppResources.Tour_AddText!),
        new(Icons.Calendar, AppResources.Common_Today!, AppResources.Tour_TodayText!),
        new(Icons.Tag, AppResources.Pages_Categories!, AppResources.Home_NoCategoriesText!),
        new(Icons.Phone, AppResources.Tour_PrivacyTitle!, AppResources.Settings_Footer!)
    ];

    public TourPage()
    {
        InitializeComponent();
        Slides.ItemsSource = _slides;
    }

    private void Slides_OnPositionChanged(object? sender, PositionChangedEventArgs e)
        => Next.Text = e.CurrentPosition == _slides.Length - 1
            ? AppResources.Tour_Done
            : AppResources.AuthSettings_Next;

    private void Next_OnClicked(object? sender, EventArgs e)
    {
        if (Slides.Position < _slides.Length - 1)
        {
            Slides.Position++;
            return;
        }

        Close_OnClicked(sender, e);
    }

    private void Close_OnClicked(object? sender, EventArgs e)
        => ProcessAction(async () => await Navigation.PopModalAsync());
}
