using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using AndroidX.Core.View;
using AndroidX.Work;
using Profitocracy.Mobile.Platforms.Android.Work;
using Configuration = Android.Content.Res.Configuration;

namespace Profitocracy.Mobile;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        UpdateNavigationBarIcons(Resources?.Configuration);

        // Initialize any platform-specific services or configurations here
        var repeatInterval =
#if DEBUG
            TimeSpan.FromMilliseconds(PeriodicWorkRequest.MinPeriodicIntervalMillis);
#else
            TimeSpan.FromHours(6);
#endif

        var recurringTransactionWorkRequest = PeriodicWorkRequest.Builder
            .From<RecurringTransactionWorker>(repeatInterval).AddTag(RecurringTransactionWorker.WorkerName)
            .SetConstraints(new Constraints.Builder().SetRequiresBatteryNotLow(true)
                .SetRequiresStorageNotLow(true)
                .Build())
            .Build();
        WorkManager.GetInstance(this).Enqueue(recurringTransactionWorkRequest);
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        UpdateNavigationBarIcons(newConfig);
    }

    // On Android 11+, MAUI Chrome leaves the navigation buttons white even on light pages.
    private void UpdateNavigationBarIcons(Configuration? configuration)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30) || Window is null)
            return;

        if (WindowCompat.GetInsetsController(Window, Window.DecorView) is { } controller)
            controller.AppearanceLightNavigationBars = (configuration?.UiMode & UiMode.NightMask) != UiMode.NightYes;
    }
}
