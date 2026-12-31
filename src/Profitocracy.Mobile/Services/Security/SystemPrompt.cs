namespace Profitocracy.Mobile.Services.Security;

internal static class SystemPrompt
{
    public static IDisposable? Begin()
    {
#if ANDROID
        return MainActivity.BeginSystemPrompt();
#elif IOS
        return SceneDelegate.BeginSystemPrompt();
#endif
    }
}
