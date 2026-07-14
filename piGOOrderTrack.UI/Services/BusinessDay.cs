namespace piGOOrderTrack.UI.Services;

/// <summary>
/// Business day == CALENDAR day (00:00 → next day 00:00, local time).
/// The former 06:00→03:00 window rule is REMOVED: sales after midnight belong
/// to the NEW day. Windows are half-open [From, To).
/// </summary>
public static class BusinessDay
{
    /// <summary>Local window of the calendar day containing the given local instant: [00:00, next 00:00).</summary>
    public static (DateTime From, DateTime To) CurrentWindow(DateTime localNow)
    {
        var start = localNow.Date;
        return (start, start.AddDays(1));
    }
}
