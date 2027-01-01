using Android.Content.Res;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Text.Method;
using Android.Widget;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using Profitocracy.Mobile.Views.Shared.Controls;

namespace Profitocracy.Mobile.Platforms.Android;

internal static class AndroidHandlers
{
    internal static void Configure(IMauiHandlersCollection handlers)
    {
        handlers.AddHandler<Shell, Renderers.AppShellRenderer>();
        MaterialPickers.Configure();
        // With Android's default font padding, Schibsted Grotesk sits too low in labels.
        LabelHandler.Mapper.AppendToMapping("IncludeFontPadding", (handler, _) =>
            handler.PlatformView.SetIncludeFontPadding(false));
        EntryHandler.Mapper.AppendToMapping(nameof(IEntry.Keyboard), (handler, view) =>
        {
            if (view is not Entry { StyleClass: { } classes })
                return;

            var isUnsignedAmount = classes.Contains("UnsignedAmount");
            if (!isUnsignedAmount && !classes.Contains("Amount"))
                return;

            var field = handler.PlatformView;
            var inputType = field.InputType;

            // The transaction type sets the sign, so users enter only the amount.
            if (isUnsignedAmount)
                inputType &= ~InputTypes.NumberFlagSigned;

            var allowSign = (inputType & InputTypes.NumberFlagSigned) != 0;
            field.KeyListener = DigitsKeyListener.GetInstance(allowSign ? "0123456789.,-+" : "0123456789.,");
            field.SetRawInputType(inputType);
        });
    }

    internal static void DrawField(EditText editText, IView view)
    {
        if (view is BorderlessEntry)
        {
            editText.BackgroundTintList = ColorStateList.ValueOf(global::Android.Graphics.Color.Transparent);
            return;
        }

        var fill = (view as VisualElement)?.BackgroundColor ?? Colors.Transparent;
        var context = editText.Context!;
        var field = new GradientDrawable();
        field.SetCornerRadius(context.ToPixels(12));
        field.SetColor(fill.ToPlatform());
        field.SetStroke((int)context.ToPixels(1), MauiProgram.FieldBorderColor.ToPlatform());

        editText.Background = field;
        var horizontal = (int)context.ToPixels(12);
        var vertical = (int)context.ToPixels(10);
        editText.SetPadding(horizontal, vertical, horizontal, vertical);
    }
}
