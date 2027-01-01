using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Views.Inspectors;
using AndroidX.Core.View;
using AndroidX.Work;
using Profitocracy.Mobile.Resources.Strings;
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
    private ScreenReceiver? _screenReceiver;
    private Dialog? _lockCover;
    private RenderEffect? _privacyBlur;
    private ModalFocusListener? _modalFocus;
    private readonly WindowPrivacy _privacy = new();

    internal int BackgroundGeneration => _privacy.BackgroundGeneration;

    internal static IDisposable? BeginSystemPrompt() =>
        OperatingSystem.IsAndroidVersionAtLeast(31)
            ? (Platform.CurrentActivity as MainActivity)?._privacy.BeginPrompt()
            : null;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        UpdateNavigationBarIcons(Resources?.Configuration);

        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            _privacyBlur = RenderEffect.CreateBlurEffect(60, 60, Shader.TileMode.Clamp!);
            // Android may capture the screen behind a permission dialog before OnStop.
            _privacy.PromptChanged += ProtectScreenshots;
        }

        // Pressing Home can capture the Recents preview before the blur appears.
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            SetRecentsScreenshotEnabled(false);

        _screenReceiver = new ScreenReceiver(this);
        var screenEvents = new IntentFilter(Intent.ActionScreenOff);
        screenEvents.AddAction(Intent.ActionScreenOn);
        RegisterReceiver(_screenReceiver, screenEvents);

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

    // On newer Android versions, opening Recents can trigger this callback without OnPause.
    public override void OnTopResumedActivityChanged(bool isTopResumedActivity)
    {
        base.OnTopResumedActivityChanged(isTopResumedActivity);

        // In split screen, the user can still see and use both apps.
        if (isTopResumedActivity)
            Activate();
        else if (!IsInMultiWindowMode)
            Deactivate();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        UpdateWindowFocus(hasFocus);
    }

    private sealed class ModalFocusListener(MainActivity activity) : Java.Lang.Object,
        ViewTreeObserver.IOnWindowFocusChangeListener
    {
        public void OnWindowFocusChanged(bool hasFocus) => activity.UpdateWindowFocus(hasFocus);
    }

    private void UpdateWindowFocus(bool hasFocus)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(31))
            return;

        // The window can lose focus before OnPause when the user opens Recents.
        if (!hasFocus)
        {
            foreach (var view in WindowInspector.GlobalWindowViews)
            {
                if (view == _lockCover?.Window?.DecorView)
                    continue;

                WatchModal(view);
                hasFocus |= view.HasWindowFocus;
            }
        }

        var wasHidden = _privacy.IsHidden;
        _privacy.FocusChanged(hasFocus, IsInMultiWindowMode);
        if (_lockCover is null && wasHidden != _privacy.IsHidden)
            SetPrivacyBlur(_privacy.IsHidden);
    }

    private void WatchModal(Android.Views.View view)
    {
        if (view == Window?.DecorView || view.ViewTreeObserver is not { IsAlive: true } observer)
            return;

        _modalFocus ??= new ModalFocusListener(this);
        observer.RemoveOnWindowFocusChangeListener(_modalFocus);
        observer.AddOnWindowFocusChangeListener(_modalFocus);
    }

    protected override void OnUserLeaveHint()
    {
        if (!IsInMultiWindowMode)
            Deactivate();

        base.OnUserLeaveHint();
    }

    protected override void OnPause()
    {
        Deactivate();
        base.OnPause();
    }

    protected override void OnStop()
    {
        // A permission dialog can trigger OnUserLeaveHint and OnPause without stopping the activity.
        Deactivate(stopped: true);
        base.OnStop();
    }

    protected override void OnResume()
    {
        base.OnResume();
        Activate();
    }

    protected override void OnDestroy()
    {
        _privacy.Pause(stopped: true);
        _privacy.PromptChanged -= ProtectScreenshots;
        if (OperatingSystem.IsAndroidVersionAtLeast(31) && _modalFocus is not null)
        {
            foreach (var view in WindowInspector.GlobalWindowViews)
                view.ViewTreeObserver?.RemoveOnWindowFocusChangeListener(_modalFocus);
        }
        _lockCover?.Dismiss();
        _privacyBlur?.Dispose();
        UnregisterReceiver(_screenReceiver);
        base.OnDestroy();
    }

    private static App CurrentApp => (App)Microsoft.Maui.Controls.Application.Current!;

    private void Deactivate(bool stopped = false)
    {
        var wasHidden = _privacy.IsHidden;
        _privacy.Pause(stopped);
        if (!wasHidden && _privacy.IsHidden)
            SetPrivacyBlur(true);
    }

    private async void Activate()
    {
        _privacy.Resume();
        var locking = CurrentApp.LockIfNeeded();
        if (!locking.IsCompleted)
            ShowLockCover();

        var canReveal = await locking;
        if (!_privacy.IsActive)
            return;

        if (!canReveal)
        {
            var retry = new Android.Widget.Button(this) { Text = AppResources.CommonError_InternalErrorTryAgain };
            retry.Click += (_, _) => Activate();
            ShowLockCover().SetContentView(retry);
            return;
        }

        SetPrivacyBlur(false);
        _lockCover?.Dismiss();
        _lockCover = null;
    }

    // Blur does not block taps. On older Android versions, FLAG_SECURE only blocks screenshots.
    private Dialog ShowLockCover()
    {
        if (_lockCover is not null)
            return _lockCover;

        _lockCover = new Dialog(this, Android.Resource.Style.ThemeDeviceDefaultNoActionBar);
        _lockCover.SetCancelable(false);
        _lockCover.Show();
        return _lockCover;
    }

    /// <summary>
    /// Requires reauthentication after the screen turns off.
    /// </summary>
    private sealed class ScreenReceiver(MainActivity activity) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            CurrentApp.RequireAuthentication();

            // Android may deliver only the last event to a frozen app, even after it resumes.
            if (intent?.Action == Intent.ActionScreenOn && activity._privacy.IsActive)
                activity.Activate();
        }
    }

    /// <summary>
    /// Hides balances in Recents.
    /// </summary>
    private void SetPrivacyBlur(bool isHidden)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            // Modal pages and dialogs use separate windows.
            var blur = isHidden ? _privacyBlur : null;
            foreach (var view in WindowInspector.GlobalWindowViews)
            {
                if (view == _lockCover?.Window?.DecorView)
                    continue;

                if (!isHidden)
                    WatchModal(view);
                view.SetRenderEffect(blur);
            }
        }
        else
        {
            ProtectScreenshots(isHidden);
        }
    }

    private void ProtectScreenshots(bool protect)
    {
        if (protect)
            Window?.AddFlags(WindowManagerFlags.Secure);
        else
            Window?.ClearFlags(WindowManagerFlags.Secure);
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
