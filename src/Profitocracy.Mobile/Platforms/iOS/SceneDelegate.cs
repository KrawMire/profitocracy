using System.Runtime.InteropServices;
using Foundation;
using Profitocracy.Mobile.Resources.Strings;
using UIKit;

namespace Profitocracy.Mobile;

/// <summary>
/// Scene delegate referenced by UIApplicationSceneManifest in Info.plist.
/// Apps built with the iOS 27 SDK must use the UIScene life cycle.
/// </summary>
[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
    // Info.plist limits the app to one scene, so prompts can share this state without a window reference.
    private static readonly ScenePrivacy Privacy = new();
    private UIWindow? _privacyWindow;
    private NSObject[] _lockObservers = [];
    private UIButton? _retry;

    private static App CurrentApp => (App)Microsoft.Maui.Controls.Application.Current!;

    internal static int BackgroundGeneration => Privacy.BackgroundGeneration;
    internal static IDisposable BeginSystemPrompt() => Privacy.BeginSystemPrompt();
    internal static Task WaitUntilActiveAsync(CancellationToken cancellationToken) =>
        Privacy.WaitUntilActiveAsync(cancellationToken);

    // Darwin's CLOCK_MONOTONIC_RAW counts device sleep and ignores wall-clock adjustments.
    private const int ClockMonotonicRaw = 4;

    [DllImport(ObjCRuntime.Constants.SystemLibrary, EntryPoint = "clock_gettime_nsec_np")]
    private static extern ulong ClockNanoseconds(int clock);

    private static TimeSpan Now => TimeSpan.FromTicks((long)(ClockNanoseconds(ClockMonotonicRaw) / 100));

    public override void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        base.WillConnect(scene, session, connectionOptions);
        var blur = new UIVisualEffectView(UIBlurEffect.FromStyle(UIBlurEffectStyle.Regular))
        {
            AccessibilityViewIsModal = true,
        };
        // The MAUI window must stay key for keyboard input and modal navigation.
        _privacyWindow = new UIWindow((UIWindowScene)scene)
        {
            WindowLevel = UIWindowLevel.Alert + 1,
            BackgroundColor = UIColor.Clear,
            RootViewController = new UIViewController { View = blur },
            Hidden = false,
        };

        // Detect device locks through protected data notifications. Suspended apps receive them on resume.
        _lockObservers =
        [
            UIApplication.Notifications.ObserveProtectedDataWillBecomeUnavailable((_, _) => OnDeviceLocked(scene)),
            UIApplication.Notifications.ObserveProtectedDataDidBecomeAvailable((_, _) => OnDeviceLocked(scene)),
        ];
    }

    public override void OnResignActivation(UIScene scene)
    {
        Privacy.ResignActivation();
        if (Privacy.IsCovered)
            ShowPrivacyBlur();
        base.OnResignActivation(scene);
    }

    public override void DidEnterBackground(UIScene scene)
    {
        Privacy.EnterBackground(Now);
        ShowPrivacyBlur();
        base.DidEnterBackground(scene);
    }

    public override void DidDisconnect(UIScene scene)
    {
        Privacy.Disconnect(Now);
        foreach (var observer in _lockObservers)
        {
            NSNotificationCenter.DefaultCenter.RemoveObserver(observer);
            observer.Dispose();
        }
        _lockObservers = [];
        _retry?.RemoveFromSuperview();
        _retry = null;
        if (_privacyWindow is not null)
        {
            _privacyWindow.Hidden = true;
            _privacyWindow.WindowScene = null;
            _privacyWindow.Dispose();
            _privacyWindow = null;
        }
        base.DidDisconnect(scene);
    }

    public override void OnActivated(UIScene scene)
    {
        if (Privacy.Activate(Now))
            CurrentApp.RequireAuthentication();

        base.OnActivated(scene);
        RevealContent(scene);
    }

    private void OnDeviceLocked(UIScene scene)
    {
        ShowPrivacyBlur();
        CurrentApp.RequireAuthentication();

        if (scene.ActivationState == UISceneActivationState.ForegroundActive)
            RevealContent(scene);
    }

    private async void RevealContent(UIScene scene)
    {
        var locking = CurrentApp.LockIfNeeded();
        if (!locking.IsCompleted)
            ShowPrivacyBlur();

        // The user can leave while the authentication page opens.
        var canReveal = await locking;
        if (!Privacy.IsActive || scene.ActivationState != UISceneActivationState.ForegroundActive ||
            _privacyWindow is not { } cover)
            return;

        if (!canReveal)
        {
            ShowPrivacyBlur();
            if (_retry is null)
            {
                _retry = new UIButton(UIButtonType.System)
                {
                    Frame = cover.Bounds,
                    AutoresizingMask = UIViewAutoresizing.FlexibleDimensions,
                    BackgroundColor = UIColor.SystemBackground,
                };
                _retry.SetTitle(AppResources.CommonError_InternalErrorTryAgain, UIControlState.Normal);
                _retry.TouchUpInside += (_, _) => RevealContent(scene);
                cover.AddSubview(_retry);
            }
            return;
        }

        _retry?.RemoveFromSuperview();
        _retry = null;
        Privacy.Reveal();
        cover.Hidden = true;
    }

    private void ShowPrivacyBlur()
    {
        if (_privacyWindow is not null)
            _privacyWindow.Hidden = false;
    }
}
