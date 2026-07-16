namespace piGOOrderTrack.UI.Services;

/// <summary>
/// Single source of time for the whole application (single server, single branch).
/// TIME POLICY: all timestamps are stored in LOCAL time (Europe/Istanbul).
/// Never use DateTime.UtcNow / DateTime.Now / DateTime.Today directly — inject IClock.
/// </summary>
public interface IClock
{
    /// <summary>Current LOCAL (Europe/Istanbul) date-time. This is what gets persisted.</summary>
    DateTime Now { get; }

    /// <summary>Local calendar date of <see cref="Now"/>.</summary>
    DateTime Today { get; }
}

public class SystemClock : IClock
{
    private static readonly TimeZoneInfo Zone = ResolveZone();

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

    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

    public DateTime Today => Now.Date;
}
