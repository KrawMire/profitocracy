using Android.Text.Format;
using AndroidX.Fragment.App;
using Google.Android.Material.DatePicker;
using Google.Android.Material.TimePicker;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Profitocracy.Mobile.Platforms.Android;

/// <summary>
/// Replaces the system date and time dialogs with the Material 3 calendar and clock.
/// Keeps the MAUI fields unchanged. MAUI's Material 3 handlers restyle the fields
/// and open the picker from a small icon rather than the whole field.
/// </summary>
internal static class MaterialPickers
{
    private const string DialogTag = "MaterialPicker";

    public static void Configure()
    {
        DatePickerHandler.Mapper.AppendToMapping(DialogTag, (handler, _) =>
            handler.PlatformView.ShowPicker = () => ShowDatePicker(handler));
        TimePickerHandler.Mapper.AppendToMapping(DialogTag, (handler, _) =>
            handler.PlatformView.ShowPicker = () => ShowTimePicker(handler));
    }

    private static void ShowDatePicker(IDatePickerHandler handler)
    {
        // The date picker expects midnight UTC, not midnight in the device's time zone.
        var date = DateTime.SpecifyKind((handler.VirtualView.Date ?? DateTime.Today).Date, DateTimeKind.Utc);
        var dialog = MaterialDatePicker.Builder.DatePicker()
            .SetTheme(Resource.Style.MaterialPicker_Calendar)
            .SetSelection(Java.Lang.Long.ValueOf(new DateTimeOffset(date).ToUnixTimeMilliseconds()))
            .Build();

        dialog.AddOnPositiveButtonClickListener(new DateSelectedListener(milliseconds =>
            handler.VirtualView.Date = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).DateTime));
        Show(dialog);
    }

    private static void ShowTimePicker(ITimePickerHandler handler)
    {
        var time = handler.VirtualView.Time ?? TimeSpan.Zero;
        var dialog = new MaterialTimePicker.Builder()
            .SetTheme(Resource.Style.MaterialPicker_Clock)
            .SetTimeFormat(DateFormat.Is24HourFormat(handler.PlatformView.Context) ? TimeFormat.Clock24h : TimeFormat.Clock12h)
            .SetHour(time.Hours)
            .SetMinute(time.Minutes)
            .SetInputMode(MaterialTimePicker.InputModeClock)
            .Build();

        dialog.AddOnPositiveButtonClickListener(new ClickListener(() =>
            handler.VirtualView.Time = new TimeSpan(dialog.Hour, dialog.Minute, 0)));
        Show(dialog);
    }

    private static void Show(DialogFragment dialog)
    {
        var fragments = (Platform.CurrentActivity as FragmentActivity)?.SupportFragmentManager;

        // Ignore taps while a picker dialog is already open.
        if (fragments is null || fragments.IsStateSaved || fragments.FindFragmentByTag(DialogTag) is not null)
        {
            return;
        }

        dialog.ShowNow(fragments, DialogTag);
    }

    private sealed class DateSelectedListener(Action<long> onSelected)
        : Java.Lang.Object, IMaterialPickerOnPositiveButtonClickListener
    {
        public void OnPositiveButtonClick(Java.Lang.Object? selection)
        {
            if (selection is Java.Lang.Long milliseconds)
            {
                onSelected(milliseconds.LongValue());
            }
        }
    }

    private sealed class ClickListener(Action onClick) : Java.Lang.Object, global::Android.Views.View.IOnClickListener
    {
        public void OnClick(global::Android.Views.View? view) => onClick();
    }
}
