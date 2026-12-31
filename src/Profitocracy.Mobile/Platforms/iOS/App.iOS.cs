namespace Profitocracy.Mobile;

public partial class App
{
    private static async Task PresentLockPage(Page page, Page lockPage)
    {
        // Dismiss native alerts and file pickers, leaving MAUI modal pages in place.
        var controller = (page.Window?.Handler?.PlatformView as UIKit.UIWindow)?.RootViewController;
        var openPages = page.Navigation.ModalStack.Count;

        for (var i = 0; i < openPages; i++)
            controller = controller?.PresentedViewController;

        if (controller?.PresentedViewController is not null)
            await controller.DismissViewControllerAsync(false);

        await page.Navigation.PushModalAsync(lockPage, false);
    }
}
