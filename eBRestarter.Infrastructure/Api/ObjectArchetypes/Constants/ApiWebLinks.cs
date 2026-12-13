using System.Globalization;

namespace eBRestarter.Infrastructure.Api.ObjectArchetypes.Constants;

public static class ApiWebLinks
{
    public const string IpLink = "https://www.ebesucher.de/api/ip.json/data";

    public const string EarningsThisMonth = "https://www.ebesucher.de/api/visitor_exchange.json/account/earnings/";

    /// <summary>The hourly points of <paramref name="day"/>, a day as eBesucher counts it in Berlin time.</summary>
    public static string HourlyEarningsOf(DateOnly day)
    {
        string dateStr = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return $"https://www.ebesucher.de/api/visitor_exchange.json/account/earnings_hourly/{dateStr}?timezone=Europe%2FBerlin";
    }
}

