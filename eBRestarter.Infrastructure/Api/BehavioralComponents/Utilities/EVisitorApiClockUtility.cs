namespace eBRestarter.Infrastructure.Api.BehavioralComponents.Utilities;

/// <summary>
/// The time of eBesucher: today, this month and this year follow Europe/Berlin, whatever time zone this PC uses.
/// </summary>
/// <remarks>
/// On a PC that runs on UTC, the first hour of a German day still belongs to the previous day; requests in local time
/// would then miss the points of that hour.
/// </remarks>
public static class EVisitorApiClockUtility
{
    // The Windows name of the time zone of Berlin. Should Windows not know it, the local time is the best remaining guess.
    private const string BerlinTimeZoneId = "W. Europe Standard Time";

    private static readonly TimeZoneInfo ApiTimeZone = ResolveApiTimeZone();

    public static DateTimeOffset Now(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        return TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), ApiTimeZone);
    }

    /// <summary>Midnight at the start of the given day in Berlin, with the offset that applies at that moment.</summary>
    public static DateTimeOffset StartOfDay(int year, int month, int day)
    {
        DateTime midnight = new(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);

        return new DateTimeOffset(midnight, ApiTimeZone.GetUtcOffset(midnight));
    }

    private static TimeZoneInfo ResolveApiTimeZone()
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(BerlinTimeZoneId, out TimeZoneInfo? berlin))
        {
            return berlin;
        }

        return TimeZoneInfo.Local;
    }
}
