namespace piGOOrderTrack.UI.Services;

/// <summary>
/// Business-day window: 06:00 → 03:00 the next day, computed in LOCAL time.
/// Times between 00:00 and 03:00 belong to the PREVIOUS calendar day's business day.
/// TIME POLICY: all timestamps are stored in local time (see IClock), so no UTC
/// conversion happens anywhere — filter inputs and stored values share the same base.
/// </summary>
public static class BusinessDay
{
    public static readonly TimeSpan StartOfDay = TimeSpan.FromHours(6);
    public static readonly TimeSpan EndOfDay = TimeSpan.FromHours(3); // next day

    /// <summary>The business day (calendar date) that contains the given local instant.</summary>
    public static DateOnly BusinessDateOf(DateTime local)
    {
        var date = DateOnly.FromDateTime(local);
        return local.TimeOfDay < EndOfDay ? date.AddDays(-1) : date;
    }

    /// <summary>Local window [from, to) of the business day for a calendar date: 06:00 that day → 03:00 next day.</summary>
    public static (DateTime From, DateTime To) WindowOf(DateOnly businessDate)
    {
        var from = businessDate.ToDateTime(TimeOnly.FromTimeSpan(StartOfDay));
        var to = businessDate.AddDays(1).ToDateTime(TimeOnly.FromTimeSpan(EndOfDay));
        return (from, to);
    }

    /// <summary>Local window of the business day that contains the given local "now".</summary>
    public static (DateTime From, DateTime To) CurrentWindow(DateTime localNow)
        => WindowOf(BusinessDateOf(localNow));
}
