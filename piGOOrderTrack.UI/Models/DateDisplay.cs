namespace piGOOrderTrack.UI.Models;

/// <summary>App-wide display formats (§6): dd/MM/yyyy and HH:mm. Display only — stored DateTime values are untouched.</summary>
public static class DateDisplay
{
    public const string DateFormat = "dd/MM/yyyy";
    public const string TimeFormat = "HH:mm";
    public const string DateTimeFormat = "dd/MM/yyyy HH:mm";

    public static string Date(DateTime value) => value.ToString(DateFormat);
    public static string Time(DateTime value) => value.ToString(TimeFormat);
    public static string DateTimeText(DateTime value) => value.ToString(DateTimeFormat);
    public static string DateTimeText(DateTime? value) => value?.ToString(DateTimeFormat) ?? "";
}
