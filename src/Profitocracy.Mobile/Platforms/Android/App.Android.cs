using AndroidSpecific = Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using Profitocracy.Mobile.Services.Security;

namespace Profitocracy.Mobile;

public partial class App
{
    partial void ConfigureWindow(Window window)
    {
        // Keep the transaction sheet's save button above the keyboard.
        AndroidSpecific.Application.UseWindowSoftInputModeAdjust(
            On<Microsoft.Maui.Controls.PlatformConfiguration.Android>(),
            AndroidSpecific.WindowSoftInputModeAdjust.Resize);

        static TimeSpan Now() => TimeSpan.FromMilliseconds(Android.OS.SystemClock.ElapsedRealtime());
        var lockPolicy = new AppLockPolicy();
        window.Stopped += (_, _) => lockPolicy.EnterBackground(Now());
        window.Resumed += (_, _) =>
        {
            if (lockPolicy.RequiresAuthenticationOnResume(Now()))
                RequireAuthentication();
        };
    }

    private static async Task PresentLockPage(Page page, Page lockPage)
    {
        await page.Navigation.PushModalAsync(lockPage, false);
        // PushModalAsync can return before Android draws the lock screen.
        await Task.Delay(300);
    }
}
