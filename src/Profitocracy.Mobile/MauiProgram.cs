using CommunityToolkit.Maui;
using Microsoft.Maui.Platform;
using Plugin.LocalNotification;
using Plugin.Maui.AppRating;
using Profitocracy.Core;
using Profitocracy.Infrastructure;
using Profitocracy.Mobile.Services;
using Profitocracy.Mobile.Services.Security;
using Profitocracy.Mobile.Utils;
using Profitocracy.Mobile.ViewModels.Auth;
using Profitocracy.Mobile.ViewModels.Categories;
using Profitocracy.Mobile.ViewModels.Home;
using Profitocracy.Mobile.ViewModels.Overview;
using Profitocracy.Mobile.ViewModels.Profiles;
using Profitocracy.Mobile.ViewModels.Settings;
using Profitocracy.Mobile.ViewModels.Transactions;
using Profitocracy.Mobile.Views.Auth;
using Profitocracy.Mobile.Views.Home.Pages;
using Profitocracy.Mobile.Views.Overview.Pages;
using Profitocracy.Mobile.Views.Settings.Pages;
using Profitocracy.Mobile.Views.Shared.Controls;
using Profitocracy.Mobile.Views.Transactions.Pages;
#if ANDROID
using static Profitocracy.Mobile.Platforms.Android.AndroidHandlers;
#endif
#if DEBUG
using Microsoft.Extensions.Logging;
#endif

namespace Profitocracy.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

#pragma warning disable CA1416 // This call site is reachable on ....
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("SchibstedGrotesk-Regular.ttf", "SansRegular");
                fonts.AddFont("SchibstedGrotesk-Medium.ttf", "SansMedium");
                fonts.AddFont("SchibstedGrotesk-SemiBold.ttf", "SansSemiBold");
                fonts.AddFont("SchibstedGrotesk-Bold.ttf", "SansBold");
                fonts.AddFont("IBMPlexMono-Regular.ttf", "PlexMono");
                fonts.AddFont("IBMPlexMono-Medium.ttf", "PlexMonoMedium");
                fonts.AddFont("Ionicons.ttf", "Ionicons");
            })
            .ConfigureMauiHandlers(handlers =>
            {
#if IOS
                handlers.AddHandler<Shell, Platforms.iOS.Renderers.AppShellRenderer>();
#elif ANDROID
                Platforms.Android.AndroidHandlers.Configure(handlers);
#endif
            })
            .ConfigureEntries()
            .RegisterAppServices()
            .RegisterViewModels()
            .RegisterViews()
            .UseLocalNotification();
#pragma warning restore CA1416

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var infrastructureConfig = new InfrastructureConfiguration
        {
            AppDirectoryPath = FileSystem.AppDataDirectory
        };

        builder.Services
            .RegisterInfrastructureServices(infrastructureConfig)
            .RegisterCoreServices()
            .AddSingleton<IBiometricAuth, BiometricAuth>()
            .AddSingleton(AppRating.Default!);

		var app = builder.Build();
		ServiceHelper.Initialize(app.Services);
		return app;
	}

	// Redraw the border when a theme change updates the background.
	private static MauiAppBuilder ConfigureEntries(this MauiAppBuilder mauiAppBuilder)
	{
		Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(IView.Background), (handler, view) =>
			DrawField(handler.PlatformView, view));

		Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping(nameof(IView.Background), (handler, view) =>
			DrawField(handler.PlatformView, view));
		Microsoft.Maui.Handlers.DatePickerHandler.Mapper.AppendToMapping(nameof(IView.Background), (handler, view) =>
			DrawField(handler.PlatformView, view));
		Microsoft.Maui.Handlers.TimePickerHandler.Mapper.AppendToMapping(nameof(IView.Background), (handler, view) =>
			DrawField(handler.PlatformView, view));

		return mauiAppBuilder;
	}

#if IOS
	private static void DrawField(UIKit.UITextField textField, IView view)
	{
		var fill = (view as VisualElement)?.BackgroundColor ?? Colors.Transparent;

		textField.BorderStyle = UIKit.UITextBorderStyle.None;
		if (view is BorderlessEntry)
			return;

		textField.Layer.CornerRadius = 12;
		textField.Layer.BorderWidth = 1;
		textField.Layer.BorderColor = FieldBorderColor.ToCGColor();
		textField.BackgroundColor = fill.ToPlatform();
		textField.LeftView = new UIKit.UIView(new CoreGraphics.CGRect(0, 0, 12, 1));
		textField.LeftViewMode = UIKit.UITextFieldViewMode.Always;
		textField.RightView = new UIKit.UIView(new CoreGraphics.CGRect(0, 0, 12, 1));
		textField.RightViewMode = UIKit.UITextFieldViewMode.Always;
	}
#endif

	internal static Color FieldBorderColor
	{
		get
		{
			var app = Application.Current;
			var key = app?.RequestedTheme == AppTheme.Dark ? "DarkLine" : "Line";
			return app?.Resources.TryGetValue(key, out var value) == true && value is Color color
				? color
				: Colors.Gray;
		}
	}

	private static MauiAppBuilder RegisterAppServices(this MauiAppBuilder mauiAppBuilder)
	{
		_ = mauiAppBuilder.Services
			.AddSingleton<AppShell>()
			.AddSingleton<AppInit>()
			.AddTransient<BackupImportService>();

        return mauiAppBuilder;
    }

    private static MauiAppBuilder RegisterViewModels(this MauiAppBuilder mauiAppBuilder)
    {
        _ = mauiAppBuilder.Services
            .AddTransient<AuthPageViewModel>()
            .AddTransient<HomePageViewModel>()
            .AddTransient<NewPeriodSelectionPageViewModel>()
            .AddTransient<EditTransactionPageViewModel>()
            .AddTransient<FilteredTransactionsPageViewModel>()
            .AddTransient<TransactionsPageViewModel>()
            .AddTransient<RecurringTransactionsPageViewModel>()
            .AddTransient<ExpenseCategoriesSettingsPageViewModel>()
            .AddTransient<EditExpenseCategoryPageViewModel>()
            .AddTransient<OverviewPageViewModel>()
            .AddTransient<OverviewFiltersPageViewModel>()
            .AddTransient<LanguageSettingsViewModel>()
            .AddTransient<ProfileSettingsPageViewModel>()
            .AddTransient<TransactionsFiltersPageViewModel>()
            .AddTransient<ImportExportSettingsPageViewModel>()
            .AddTransient<EditProfilePageViewModel>()
            .AddTransient<ThemeSettingsPageViewModel>()
            .AddTransient<SettingsPageViewModel>()
            .AddTransient<NotificationsSettingsPageViewModel>()
            .AddTransient<AuthSettingsPageViewModel>();

        return mauiAppBuilder;
    }

    private static MauiAppBuilder RegisterViews(this MauiAppBuilder mauiAppBuilder)
    {
        _ = mauiAppBuilder.Services
            .AddTransient<AuthPage>()
            .AddTransient<HomePage>()
            .AddTransient<NewPeriodSelectionPage>()
            .AddTransient<TransactionsPage>()
            .AddTransient<RecurringTransactionsPage>()
            .AddTransient<FilteredTransactionsPage>()
            .AddTransient<EditTransactionPage>()
            .AddTransient<ExpenseCategoriesSettingsPage>()
            .AddTransient<EditExpenseCategoryPage>()
            .AddTransient<OverviewPage>()
            .AddTransient<ProfilesSettingsPage>()
            .AddTransient<EditProfilePage>()
            .AddTransient<NotificationsSettingsPage>()
            .AddTransient<ThemeSettingsPage>()
            .AddTransient<ImportExportSettingsPage>()
            .AddTransient<LanguageSettingsPage>()
            .AddTransient<AuthSettingsPage>()
            .AddTransient<SettingsPage>();

        return mauiAppBuilder;
    }
}
