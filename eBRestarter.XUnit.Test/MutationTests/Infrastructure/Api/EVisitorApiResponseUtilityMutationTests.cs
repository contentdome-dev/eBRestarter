using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Utilities;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Api;

[Trait("Category", "Mutation")]
public sealed class EVisitorApiResponseUtilityMutationTests
{
    private const int DaysInNovember = 30;

    private readonly ILogger _logger = NullLogger.Instance;

    [Fact]
    public void ParseDailyEarnings_ShouldThrowArgumentNullException_WhenTheLoggerIsNull()
    {
        Should.Throw<ArgumentNullException>(() => EVisitorApiResponseUtility.ParseDailyEarnings("[]", 2026, 11, null!));
    }

    [Fact]
    public void ParseHourlyEarnings_ShouldThrowArgumentNullException_WhenTheLoggerIsNull()
    {
        Should.Throw<ArgumentNullException>(() => EVisitorApiResponseUtility.ParseHourlyEarnings("[]", null!));
    }

    [Fact]
    public void ParseIpInfo_ShouldThrowArgumentNullException_WhenTheLoggerIsNull()
    {
        Should.Throw<ArgumentNullException>(() => EVisitorApiResponseUtility.ParseIpInfo("{}", null!));
    }

    [Fact]
    public void ParseMonthlyEarnings_ShouldThrowArgumentNullException_WhenTheLoggerIsNull()
    {
        Should.Throw<ArgumentNullException>(() => EVisitorApiResponseUtility.ParseMonthlyEarnings("[]", 2026, null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseDailyEarnings_ShouldReturnZerosForEveryDay_WhenTheContentIsMissing(string? content)
    {
        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings(content!, 2026, 11, _logger);

        result.Length.ShouldBe(DaysInNovember);
        result.ShouldAllBe(value => value == 0.0);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "from_w3c": "2026-11-03T08:00:00Z", "value": 4.5 }""")]
    [InlineData("42")]
    [InlineData("\"text\"")]
    public void ParseDailyAndMonthlyEarnings_ShouldReturnZeros_WhenTheContentIsNoList(string content)
    {
        double[] daily = EVisitorApiResponseUtility.ParseDailyEarnings(content, 2026, 11, _logger);
        double[] monthly = EVisitorApiResponseUtility.ParseMonthlyEarnings(content, 2026, _logger);

        daily.Length.ShouldBe(DaysInNovember);
        daily.ShouldAllBe(value => value == 0.0);
        monthly.Length.ShouldBe(12);
        monthly.ShouldAllBe(value => value == 0.0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void ParseDailyEarnings_ShouldRejectAMonthThatDoesNotExist(int month)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => EVisitorApiResponseUtility.ParseDailyEarnings("[]", 2026, month, _logger));
    }

    [Fact]
    public void ParseDailyEarnings_ShouldBookAndRoundTheFirstAndTheLastDayOfTheMonth()
    {
        const string json = """
            [
              { "from_w3c": "2026-11-01T08:00:00Z", "value": 1.234 },
              { "from_w3c": "2026-11-15T08:00:00Z", "value": 0.5 },
              { "from_w3c": "2026-11-30T08:00:00Z", "value": 2.3456 }
            ]
            """;

        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings(json, 2026, 11, _logger);

        result.Length.ShouldBe(DaysInNovember);
        result[0].ShouldBe(1.23);
        result[14].ShouldBe(0.5);
        result[29].ShouldBe(2.35);
    }

    [Fact]
    public void ParseDailyEarnings_ShouldSkipDaysOutsideTheMonthAndKeepParsing()
    {
        const string json = """
            [
              { "from_w3c": "2026-10-31T08:00:00Z", "value": 5 },
              { "from_w3c": "2025-11-02T08:00:00Z", "value": 7 },
              { "from_w3c": "2026-11-02T08:00:00Z", "value": 1.5 }
            ]
            """;

        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings(json, 2026, 11, _logger);

        result[1].ShouldBe(1.5);
        result.Sum().ShouldBe(1.5);
    }

    [Theory]
    [InlineData("12.5", 12.5)]
    [InlineData("\"12.5\"", 12.5)]
    [InlineData("\",5\"", 0.5)]
    [InlineData("\"abc\"", 0.0)]
    [InlineData("\"\"", 0.0)]
    [InlineData("null", 0.0)]
    [InlineData("true", 0.0)]
    public void ParseDailyEarnings_ShouldReadTheValueOfAnEntry(string jsonValue, double expected)
    {
        string json = $$"""[{ "from_w3c": "2026-11-03T08:00:00Z", "value": {{jsonValue}} }]""";

        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings(json, 2026, 11, _logger);

        result[2].ShouldBe(expected);
    }

    [Fact]
    public void ParseDailyEarnings_ShouldCountZero_WhenAnEntryHasNoValue()
    {
        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings("""[{ "from_w3c": "2026-11-03T08:00:00Z" }]""", 2026, 11, _logger);

        result.ShouldAllBe(value => value == 0.0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("42")]
    public void ParseHourlyEarnings_ShouldReturnZerosForEveryHour_WhenTheContentHasNoHours(string? content)
    {
        double[] result = EVisitorApiResponseUtility.ParseHourlyEarnings(content!, _logger);

        result.Length.ShouldBe(24);
        result.ShouldAllBe(value => value == 0.0);
    }

    [Fact]
    public void ParseHourlyEarnings_ShouldMapTheFirstAndTheLastHourOfAnObject()
    {
        double[] result = EVisitorApiResponseUtility.ParseHourlyEarnings("""{ "1": 1.234, "24": 3 }""", _logger);

        result[0].ShouldBe(1.23);
        result[23].ShouldBe(3.0);
    }

    [Theory]
    [InlineData("""{ "25": 9, "2": 2.5 }""")]
    [InlineData("""{ "0": 9, "2": 2.5 }""")]
    [InlineData("""{ "-1": 9, "2": 2.5 }""")]
    [InlineData("""{ "hour": 9, "2": 2.5 }""")]
    public void ParseHourlyEarnings_ShouldIgnoreKeysThatAreNoHourOfTheDay(string json)
    {
        double[] result = EVisitorApiResponseUtility.ParseHourlyEarnings(json, _logger);

        result[1].ShouldBe(2.5);
        result.Sum().ShouldBe(2.5);
    }

    [Fact]
    public void ParseHourlyEarnings_ShouldTakeTheFirstTwentyFourElementsOfAnArray()
    {
        string json = "[" + string.Join(",", Enumerable.Range(1, 25)) + "]";

        double[] result = EVisitorApiResponseUtility.ParseHourlyEarnings(json, _logger);

        result.Length.ShouldBe(24);
        result[0].ShouldBe(1.0);
        result[23].ShouldBe(24.0);
    }

    [Fact]
    public void ParseHourlyEarnings_ShouldRoundTheElementsOfAnArray()
    {
        double[] result = EVisitorApiResponseUtility.ParseHourlyEarnings("""[1.234, 0, 2.3456]""", _logger);

        result[0].ShouldBe(1.23);
        result[1].ShouldBe(0.0);
        result[2].ShouldBe(2.35);
    }

    [Theory]
    [InlineData("""[1.5, "n/a", 2.5]""")]
    [InlineData("""[1.5, null, 2.5]""")]
    [InlineData("""[1.5, 1e400, 2.5]""")]
    [InlineData("""{ "1": 1.5, "2": "n/a", "3": 2.5 }""")]
    [InlineData("""{ "1": 1.5, "2": null, "3": 2.5 }""")]
    public void ParseHourlyEarnings_ShouldCountAnUnreadableHourAsZero_AndKeepReadingTheOthers(string json)
    {
        double[] result = EVisitorApiResponseUtility.ParseHourlyEarnings(json, _logger);

        result[0].ShouldBe(1.5);
        result[1].ShouldBe(0.0);
        result[2].ShouldBe(2.5);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseIpInfo_ShouldReturnNull_WhenTheContentIsMissing(string? content)
    {
        EVisitorApiResponseUtility.ParseIpInfo(content!, _logger).ShouldBeNull();
    }

    [Fact]
    public void ParseIpInfo_ShouldUseTheFallback_WhenAPropertyIsNoString()
    {
        IpInfoData? result = EVisitorApiResponseUtility.ParseIpInfo("""{ "ip": 123, "host": null, "countryCode": "DE", "countryName": "Germany" }""", _logger);

        result.ShouldNotBeNull();
        result.IpAddress.ShouldBe("-");
        result.Hostname.ShouldBe("-");
        result.CountryCode.ShouldBe("DE");
        result.CountryName.ShouldBe("Germany");
    }

    [Fact]
    public void ParseIpInfo_ShouldUseTheFallback_WhenPropertiesAreMissing()
    {
        IpInfoData? result = EVisitorApiResponseUtility.ParseIpInfo("""{ "ip": "203.0.113.7" }""", _logger);

        result.ShouldBe(new IpInfoData("203.0.113.7", "-", "-", "-"));
    }

    [Fact]
    public void ParseIpInfo_ShouldReturnNull_WhenTheContentIsNoJson()
    {
        EVisitorApiResponseUtility.ParseIpInfo("{ not json", _logger).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseMonthlyEarnings_ShouldReturnZerosForEveryMonth_WhenTheContentIsMissing(string? content)
    {
        double[] result = EVisitorApiResponseUtility.ParseMonthlyEarnings(content!, 2026, _logger);

        result.Length.ShouldBe(12);
        result.ShouldAllBe(value => value == 0.0);
    }

    [Fact]
    public void ParseMonthlyEarnings_ShouldBookAndRoundJanuaryAndDecember()
    {
        const string json = """
            [
              { "from_w3c": "2026-01-15T08:00:00Z", "value": 1.234 },
              { "from_w3c": "2026-06-15T08:00:00Z", "value": "0.5" },
              { "from_w3c": "2026-12-15T08:00:00Z", "value": 2.3456 }
            ]
            """;

        double[] result = EVisitorApiResponseUtility.ParseMonthlyEarnings(json, 2026, _logger);

        result.Length.ShouldBe(12);
        result[0].ShouldBe(1.23);
        result[5].ShouldBe(0.5);
        result[11].ShouldBe(2.35);
    }

    [Fact]
    public void ParseMonthlyEarnings_ShouldSkipEntriesWithoutAValidDate()
    {
        const string json = """
            [
              { "value": 4 },
              { "from_w3c": "", "value": 4 },
              { "from_w3c": "not a date", "value": 4 },
              { "from_w3c": "2026-03-01T00:00:00Z", "value": 1 }
            ]
            """;

        double[] result = EVisitorApiResponseUtility.ParseMonthlyEarnings(json, 2026, _logger);

        result[2].ShouldBe(1.0);
        result.Sum().ShouldBe(1.0);
    }

    [Theory]
    [InlineData("\"0,05\"", 0.05)]
    [InlineData("\"1,5\"", 1.5)]
    [InlineData("\"1.234,56\"", 1234.56)]
    [InlineData("\" 2.5 \"", 2.5)]
    [InlineData("1e400", 0.0)]
    [InlineData("\"1e400\"", 0.0)]
    public void ParseDailyEarnings_ShouldReadGermanNumbersAndSkipValuesThatAreTooLarge(string jsonValue, double expected)
    {
        string json = $$"""[{ "from_w3c": "2026-11-03T08:00:00Z", "value": {{jsonValue}} }]""";

        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings(json, 2026, 11, _logger);

        result[2].ShouldBe(expected);
    }

    [Fact]
    public void ParseDailyEarnings_ShouldSkipEntriesThatDoNotFit_AndKeepTheOthers()
    {
        const string json = """
            [
              1,
              "text",
              { "from_w3c": 20261104, "value": 9 },
              { "from_w3c": "2026-11-04T08:00:00Z", "value": 2 },
              null,
              { "from_w3c": "2026-11-05T08:00:00Z", "value": 3 }
            ]
            """;

        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings(json, 2026, 11, _logger);

        result[3].ShouldBe(2.0);
        result[4].ShouldBe(3.0);
        result.Sum().ShouldBe(5.0);
    }

    [Theory]
    [InlineData("2026-12-01T00:00:00+01:00", 12, 0)]
    [InlineData("2026-11-30T23:30:00+01:00", 11, 29)]
    [InlineData("2026-12-01T00:30:00+01:00", 12, 0)]
    public void ParseDailyEarnings_ShouldBookAnEntryOnTheDayWrittenByTheApi_WhateverTheTimeZoneOfThisPc(string date, int month, int dayIndex)
    {
        string json = $$"""[{ "from_w3c": "{{date}}", "value": 4 }]""";

        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings(json, 2026, month, _logger);

        result[dayIndex].ShouldBe(4.0);
    }

    [Fact]
    public void ParseDailyEarnings_ShouldReturnZeros_WhenTheJsonIsBroken()
    {
        double[] result = EVisitorApiResponseUtility.ParseDailyEarnings("[{ broken", 2026, 11, _logger);

        result.Length.ShouldBe(30);
        result.ShouldAllBe(value => value == 0.0);
    }

    [Fact]
    public void ParseMonthlyEarnings_ShouldSkipEntriesOfAnotherYear()
    {
        const string json = """
            [
              { "from_w3c": "2025-12-15T08:00:00Z", "value": 8 },
              { "from_w3c": "2027-01-15T08:00:00Z", "value": 8 },
              { "from_w3c": "2026-02-15T08:00:00Z", "value": 1 }
            ]
            """;

        double[] result = EVisitorApiResponseUtility.ParseMonthlyEarnings(json, 2026, _logger);

        result[1].ShouldBe(1.0);
        result.Sum().ShouldBe(1.0);
    }

    [Fact]
    public void ParseMonthlyEarnings_ShouldBookTheFirstOfAMonthInThatMonth_WhenTheApiWritesTheGermanOffset()
    {
        double[] result = EVisitorApiResponseUtility.ParseMonthlyEarnings("""[{ "from_w3c": "2026-03-01T00:00:00+01:00", "value": 6 }]""", 2026, _logger);

        result[2].ShouldBe(6.0);
    }
}
