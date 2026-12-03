using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;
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
        Should.Throw<ArgumentNullException>(() => EVisitorApiResponseUtility.ParseDailyEarnings("[]", DaysInNovember, null!));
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
        Should.Throw<ArgumentNullException>(() => EVisitorApiResponseUtility.ParseMonthlyEarnings("[]", null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseDailyEarnings_ShouldReturnZerosForEveryDay_WhenTheContentIsMissing(string? content)
    {
        var result = EVisitorApiResponseUtility.ParseDailyEarnings(content!, DaysInNovember, _logger);

        result.Length.ShouldBe(DaysInNovember);
        result.ShouldAllBe(value => value == 0.0);
    }

    [Fact]
    public void ParseDailyEarnings_ShouldReturnAnEmptyArray_WhenTheMonthHasNoDays()
    {
        var result = EVisitorApiResponseUtility.ParseDailyEarnings("""[{ "from_w3c": "2026-11-01T08:00:00Z", "value": 1 }]""", 0, _logger);

        result.ShouldBeEmpty();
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

        var result = EVisitorApiResponseUtility.ParseDailyEarnings(json, DaysInNovember, _logger);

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
              { "from_w3c": "2026-12-31T08:00:00Z", "value": 5 },
              { "from_w3c": "2026-12-02T08:00:00Z", "value": 1.5 }
            ]
            """;

        var result = EVisitorApiResponseUtility.ParseDailyEarnings(json, DaysInNovember, _logger);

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

        var result = EVisitorApiResponseUtility.ParseDailyEarnings(json, DaysInNovember, _logger);

        result[2].ShouldBe(expected);
    }

    [Fact]
    public void ParseDailyEarnings_ShouldCountZero_WhenAnEntryHasNoValue()
    {
        var result = EVisitorApiResponseUtility.ParseDailyEarnings("""[{ "from_w3c": "2026-11-03T08:00:00Z" }]""", DaysInNovember, _logger);

        result.ShouldAllBe(value => value == 0.0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("42")]
    public void ParseHourlyEarnings_ShouldReturnZerosForEveryHour_WhenTheContentHasNoHours(string? content)
    {
        var result = EVisitorApiResponseUtility.ParseHourlyEarnings(content!, _logger);

        result.Length.ShouldBe(24);
        result.ShouldAllBe(value => value == 0.0);
    }

    [Fact]
    public void ParseHourlyEarnings_ShouldMapTheFirstAndTheLastHourOfAnObject()
    {
        var result = EVisitorApiResponseUtility.ParseHourlyEarnings("""{ "1": 1.234, "24": 3 }""", _logger);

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
        var result = EVisitorApiResponseUtility.ParseHourlyEarnings(json, _logger);

        result[1].ShouldBe(2.5);
        result.Sum().ShouldBe(2.5);
    }

    [Fact]
    public void ParseHourlyEarnings_ShouldTakeTheFirstTwentyFourElementsOfAnArray()
    {
        string json = "[" + string.Join(",", Enumerable.Range(1, 25)) + "]";

        var result = EVisitorApiResponseUtility.ParseHourlyEarnings(json, _logger);

        result.Length.ShouldBe(24);
        result[0].ShouldBe(1.0);
        result[23].ShouldBe(24.0);
    }

    [Fact]
    public void ParseHourlyEarnings_ShouldRoundTheElementsOfAnArray()
    {
        var result = EVisitorApiResponseUtility.ParseHourlyEarnings("""[1.234, 0, 2.3456]""", _logger);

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
        var result = EVisitorApiResponseUtility.ParseHourlyEarnings(json, _logger);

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
        var result = EVisitorApiResponseUtility.ParseIpInfo("""{ "ip": 123, "host": null, "countryCode": "DE", "countryName": "Germany" }""", _logger);

        result.ShouldNotBeNull();
        result.IpAddress.ShouldBe("-");
        result.Hostname.ShouldBe("-");
        result.CountryCode.ShouldBe("DE");
        result.CountryName.ShouldBe("Germany");
    }

    [Fact]
    public void ParseIpInfo_ShouldUseTheFallback_WhenPropertiesAreMissing()
    {
        var result = EVisitorApiResponseUtility.ParseIpInfo("""{ "ip": "203.0.113.7" }""", _logger);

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
        var result = EVisitorApiResponseUtility.ParseMonthlyEarnings(content!, _logger);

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

        var result = EVisitorApiResponseUtility.ParseMonthlyEarnings(json, _logger);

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

        var result = EVisitorApiResponseUtility.ParseMonthlyEarnings(json, _logger);

        result[2].ShouldBe(1.0);
        result.Sum().ShouldBe(1.0);
    }
}
