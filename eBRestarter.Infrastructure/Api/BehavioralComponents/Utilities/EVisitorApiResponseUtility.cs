using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text.Json;

namespace eBRestarter.Infrastructure.Api.BehavioralComponents.Utilities;

public static partial class EVisitorApiResponseUtility
{

    private const string CountryCodePropertyName = "countryCode";
    private const string CountryNamePropertyName = "countryName";
    private const string DefaultFallbackString = "-";
    private const string FromW3CPropertyName = "from_w3c";
    private const string HostPropertyName = "host";
    private const int HoursInDayCount = 24;
    private const string IpPropertyName = "ip";
    private const int MonthsInYearCount = 12;
    private const string ValuePropertyName = "value";

    private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");


    /// <summary>The points of every day of <paramref name="month"/>; entries of other months are left out.</summary>
    public static double[] ParseDailyEarnings(string? jsonContent, int year, int month, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        double[] dailyEarnings = new double[DateTime.DaysInMonth(year, month)];

        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return dailyEarnings;
        }

        try
        {
            using JsonDocument jsonDocument = JsonDocument.Parse(jsonContent);

            foreach ((DateTimeOffset date, double value) in ReadHistoricalEntries(jsonDocument.RootElement))
            {
                if (date.Year == year && date.Month == month)
                {
                    dailyEarnings[date.Day - 1] += value;
                }
            }
        }
        catch (JsonException exception)
        {
            LogApiResponseParsingFailed(logger, exception, nameof(ParseDailyEarnings));
        }

        RoundToCents(dailyEarnings);

        return dailyEarnings;
    }

    public static double[] ParseHourlyEarnings(string? jsonContent, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        double[] hourly = new double[HoursInDayCount];

        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return hourly;
        }

        try
        {
            using JsonDocument jsonDocument = JsonDocument.Parse(jsonContent);

            JsonElement root = jsonDocument.RootElement;

            if (root.ValueKind == JsonValueKind.Object)
            {
                ParseHourlyEarningsFromJsonObject(root, hourly);
            }
            else if (root.ValueKind == JsonValueKind.Array)
            {
                ParseHourlyEarningsFromJsonArray(root, hourly);
            }
        }
        catch (Exception exception)
        {
            LogApiResponseParsingFailed(logger, exception, nameof(ParseHourlyEarnings));
        }

        return hourly;
    }

    public static IpInfoData? ParseIpInfo(string jsonContent, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return null;
        }

        try
        {
            using JsonDocument jsonDocument = JsonDocument.Parse(jsonContent);

            JsonElement root = jsonDocument.RootElement;

            return new IpInfoData(
                IpAddress: RetrieveStringSafe(root, IpPropertyName),
                Hostname: RetrieveStringSafe(root, HostPropertyName),
                CountryCode: RetrieveStringSafe(root, CountryCodePropertyName),
                CountryName: RetrieveStringSafe(root, CountryNamePropertyName));
        }
        catch (Exception exception)
        {
            LogApiResponseParsingFailed(logger, exception, nameof(ParseIpInfo));

            return null;
        }
    }

    /// <summary>The points of every month of <paramref name="year"/>; entries of other years are left out.</summary>
    public static double[] ParseMonthlyEarnings(string? jsonContent, int year, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        double[] monthlyEarnings = new double[MonthsInYearCount];

        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return monthlyEarnings;
        }

        try
        {
            using JsonDocument jsonDocument = JsonDocument.Parse(jsonContent);

            foreach ((DateTimeOffset date, double value) in ReadHistoricalEntries(jsonDocument.RootElement))
            {
                if (date.Year == year)
                {
                    monthlyEarnings[date.Month - 1] += value;
                }
            }
        }
        catch (JsonException exception)
        {
            LogApiResponseParsingFailed(logger, exception, nameof(ParseMonthlyEarnings));
        }

        RoundToCents(monthlyEarnings);

        return monthlyEarnings;
    }

    // Every entry on its own: one that does not fit (no object, no text date, an odd value) is skipped and does not
    // drop the entries after it. The date counts as the API writes it, with its own offset: converted to the time zone
    // of this PC, the first of a month would land in the previous month on a PC that runs on UTC.
    private static IEnumerable<(DateTimeOffset Date, double Value)> ReadHistoricalEntries(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (JsonElement element in root.EnumerateArray())
        {
            if (element.ValueKind == JsonValueKind.Object
                && element.TryGetProperty(FromW3CPropertyName, out JsonElement dateProperty)
                && dateProperty.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(dateProperty.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset date))
            {
                yield return (date, RetrieveValueSafe(element));
            }
        }
    }

    private static void RoundToCents(double[] values)
    {
        for (int index = 0; index < values.Length; index++)
        {
            values[index] = Math.Round(values[index], 2);
        }
    }

    private static void ParseHourlyEarningsFromJsonArray(JsonElement root, double[] hourly)
    {
        int index = 0;

        foreach (JsonElement element in root.EnumerateArray())
        {
            if (index >= HoursInDayCount)
            {
                break;
            }

            hourly[index] = ReadHourlyValue(element);

            index++;
        }
    }

    private static void ParseHourlyEarningsFromJsonObject(JsonElement root, double[] hourly)
    {
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (int.TryParse(property.Name, out int hour) && hour is >= 1 and <= HoursInDayCount)
            {
                hourly[hour - 1] = ReadHourlyValue(property.Value);
            }
        }
    }

    // TryGetDouble throws for strings and null, which stopped the parsing and left all later hours at 0.
    private static double ReadHourlyValue(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out double value) || !double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Round(value, 2);
    }

    private static string RetrieveStringSafe(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out JsonElement property) && property.ValueKind == JsonValueKind.String)
        {
            return property.GetString() ?? DefaultFallbackString;
        }

        return DefaultFallbackString;
    }

    private static double RetrieveValueSafe(JsonElement item)
    {
        if (!item.TryGetProperty(ValuePropertyName, out JsonElement valueProperty))
        {
            return 0.0;
        }

        double value = valueProperty.ValueKind switch
        {
            JsonValueKind.Number when valueProperty.TryGetDouble(out double number) => number,

            JsonValueKind.String => ParseNumberText(valueProperty.GetString()),

            _ => 0.0,
        };

        return double.IsFinite(value) ? value : 0.0;
    }

    // "0.05" as well as the German "0,05" and "1.234,56". NumberStyles.Any took the comma for a thousands separator,
    // so "0,05" became 5.
    private static double ParseNumberText(string? text)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
            double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, GermanCulture, out value))
        {
            return value;
        }

        return 0.0;
    }


    [LoggerMessage(
        EventId = LogEventIds.Api.ApiResponseParsingFailed,
        Level = LogLevel.Warning,
        Message = "Parsing the eBesucher API response in {ParseOperation} failed; falling back to default values.")]
    private static partial void LogApiResponseParsingFailed(ILogger logger, Exception exception, string parseOperation);
}
