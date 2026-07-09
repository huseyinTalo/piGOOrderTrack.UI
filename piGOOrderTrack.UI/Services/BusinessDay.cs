namespace piGOOrderTrack.UI.Services;

/// <summary>
/// Business-day window: 06:00 local → 03:00 next day local.
/// Times between 00:00 and 03:00 belong to the PREVIOUS calendar day's business day.
/// Data is stored in UTC; the window is computed in local (Istanbul) time and converted to UTC.
/// </summary>
public static class BusinessDay
{
    public static readonly TimeSpan StartOfDay = TimeSpan.FromHours(6);
    public static readonly TimeSpan EndOfDay = TimeSpan.FromHours(3); // next day

    private static readonly TimeZoneInfo LocalZone = ResolveZone();

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.CreateCustomTimeZone("TR+3", TimeSpan.FromHours(3), "TR+3", "TR+3");
    }

    /// <summary>The business day (local calendar date) that contains the given UTC instant.</summary>
    public static DateOnly BusinessDateOf(DateTime utc)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, LocalZone);
        var date = DateOnly.FromDateTime(local);
        return local.TimeOfDay < EndOfDay ? date.AddDays(-1) : date;
    }

    /// <summary>UTC window [from, to) of the business day for a local calendar date: 06:00 that day → 03:00 next day.</summary>
    public static (DateTime FromUtc, DateTime ToUtc) WindowOf(DateOnly businessDate)
    {
        var localFrom = businessDate.ToDateTime(TimeOnly.FromTimeSpan(StartOfDay));
        var localTo = businessDate.AddDays(1).ToDateTime(TimeOnly.FromTimeSpan(EndOfDay));
        return (ToUtc(localFrom), ToUtc(localTo));
    }

    /// <summary>UTC window of the business day that is running "now".</summary>
    public static (DateTime FromUtc, DateTime ToUtc) CurrentWindow()
        => WindowOf(BusinessDateOf(DateTime.UtcNow));

    public static DateTime ToUtc(DateTime local)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), LocalZone);
}
