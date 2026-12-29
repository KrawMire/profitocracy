namespace Profitocracy.Mobile.Views.Shared.Controls;

public partial class ModalHeaderView : ContentView
{
    public event EventHandler CloseClicked = (_, _) => { };

    public ModalHeaderView()
    {
        InitializeComponent();

        BindingContext = this;
    }

    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title),
        typeof(string),
        typeof(ModalHeaderView),
        string.Empty);

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public static readonly BindableProperty IsCloseVisibleProperty = BindableProperty.Create(
        nameof(IsCloseVisible),
        typeof(bool),
        typeof(ModalHeaderView),
        true);

    public bool IsCloseVisible
    {
        get => (bool)GetValue(IsCloseVisibleProperty);
        set => SetValue(IsCloseVisibleProperty, value);
    }

    private void CloseButton_OnClicked(object? sender, EventArgs e)
    {
        CloseClicked.Invoke(this, EventArgs.Empty);
    }
}
