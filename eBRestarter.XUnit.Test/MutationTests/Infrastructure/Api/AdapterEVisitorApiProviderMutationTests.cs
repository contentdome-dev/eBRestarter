using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Api.Adapters.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;
using ApiHttpMethod = eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums.HttpMethod;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Api;

[Trait("Category", "Mutation")]
public sealed class AdapterEVisitorApiProviderMutationTests
{
    private const int DaysInJuly = 31;
    private const string HistoricalJson = """[{ "from_w3c": "2026-07-03T08:00:00Z", "value": 4.5 }]""";
    private const string HourlyJson = """{ "3": 1.5 }""";
    private const string IpJson = """{ "ip": "203.0.113.7", "host": "host.example", "countryCode": "DE", "countryName": "Germany" }""";

    private static readonly ApiCredentials Credentials = new("surfer", "api-key");

    private readonly FakeLogger<AdapterEVisitorApiProvider> _logger = new();
    private readonly IRestClient _restClient = Substitute.For<IRestClient>();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 7, 15, 14, 30, 0, TimeSpan.Zero));

    public AdapterEVisitorApiProviderMutationTests()
    {
        _timeProvider.SetLocalTimeZone(TimeZoneInfo.Utc);
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldThrowArgumentNullException_WhenTheCredentialsAreNull()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => CreateSut().RetrieveEarningsAsync(null!));
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldRequestTodayTheMonthAndTheYearWithTheCredentials()
    {
        RespondToEverything(new ApiResponse { IsSuccess = false, StatusCode = ResponseCode.Error });
        // eBesucher counts days, months and years in Berlin time, in summer UTC+2 and in winter UTC+1.
        long nowSeconds = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
        long monthStartSeconds = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.FromHours(2)).ToUnixTimeSeconds();
        long yearStartSeconds = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1)).ToUnixTimeSeconds();

        await CreateSut().RetrieveEarningsAsync(Credentials);

        await ShouldHaveRequested(ApiWebLinks.HourlyEarningsOf(new DateOnly(2026, 7, 15)));
        await ShouldHaveRequested($"{ApiWebLinks.EarningsThisMonth}{monthStartSeconds}-{nowSeconds}");
        await ShouldHaveRequested($"{ApiWebLinks.EarningsThisMonth}{yearStartSeconds}-{nowSeconds}");
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldReturnNothing_WhenTheRequestsFail()
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => new ApiResponse
            {
                IsSuccess = false,
                StatusCode = ResponseCode.InternalServerError,
                Content = call.Arg<ApiRequest>().Url.Contains("earnings_hourly", StringComparison.Ordinal) ? HourlyJson : HistoricalJson,
            });

        EarningsData? result = await CreateSut().RetrieveEarningsAsync(Credentials);

        result.ShouldBeNull();
    }

    [Theory]
    [InlineData("hours", "hourly earnings")]
    [InlineData("days", "daily earnings")]
    [InlineData("months", "monthly earnings")]
    public async Task RetrieveEarningsAsync_ShouldReturnNothing_AndNameTheFailedRequest_WhenOneOfTheRequestsFails(string failingRequest, string dataType)
    {
        long monthStartSeconds = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.FromHours(2)).ToUnixTimeSeconds();
        long yearStartSeconds = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1)).ToUnixTimeSeconds();
        string failingUrl = failingRequest switch
        {
            "hours" => ApiWebLinks.HourlyEarningsOf(new DateOnly(2026, 7, 15)),
            "days" => $"{ApiWebLinks.EarningsThisMonth}{monthStartSeconds}-",
            _ => $"{ApiWebLinks.EarningsThisMonth}{yearStartSeconds}-",
        };
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string url = call.Arg<ApiRequest>().Url;

                return new ApiResponse
                {
                    IsSuccess = !url.StartsWith(failingUrl, StringComparison.Ordinal),
                    StatusCode = ResponseCode.Success,
                    Content = url.Contains("earnings_hourly", StringComparison.Ordinal) ? HourlyJson : HistoricalJson,
                };
            });

        EarningsData? result = await CreateSut().RetrieveEarningsAsync(Credentials);

        result.ShouldBeNull();
        _logger.LatestRecord.Exception.ShouldBeOfType<HttpRequestException>().Message.ShouldBe($"The request for the {dataType} failed.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task RetrieveEarningsAsync_ShouldReturnZeros_WhenTheResponsesHaveNoContent(string? content)
    {
        RespondToEverything(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = content });

        EarningsData? result = await CreateSut().RetrieveEarningsAsync(Credentials);

        ShouldBeEmptyEarnings(result);
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldAddUpTheParsedEarnings()
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => new ApiResponse
            {
                IsSuccess = true,
                StatusCode = ResponseCode.Success,
                Content = call.Arg<ApiRequest>().Url.Contains("earnings_hourly", StringComparison.Ordinal) ? HourlyJson : HistoricalJson,
            });

        EarningsData? result = await CreateSut().RetrieveEarningsAsync(Credentials);

        result.ShouldNotBeNull();
        result.HourlyEarnings[2].ShouldBe(1.5);
        result.TodaySum.ShouldBe(1.5);
        result.DailyEarnings.Length.ShouldBe(DaysInJuly);
        result.DailyEarnings[2].ShouldBe(4.5);
        result.MonthlySum.ShouldBe(4.5);
        result.MonthlyEarnings[6].ShouldBe(4.5);
        result.YearlySum.ShouldBe(4.5);
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldReturnNull_WhenTheClientThrows()
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));

        EarningsData? result = await CreateSut().RetrieveEarningsAsync(Credentials);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task RetrieveIpInfoAsync_ShouldRequestTheIpEndpointWithoutCredentials()
    {
        RespondToEverything(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = IpJson });

        IpInfoData? result = await CreateSut().RetrieveIpInfoAsync();

        result.ShouldBe(new IpInfoData("203.0.113.7", "host.example", "DE", "Germany"));
        await _restClient.Received(1).ExecuteGetAsync(
            Arg.Is<ApiRequest>(request => request.Url == ApiWebLinks.IpLink && request.Method == ApiHttpMethod.GET && request.Username == null && request.Password == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetrieveIpInfoAsync_ShouldReturnNull_WhenTheRequestFailsEvenIfContentIsPresent()
    {
        RespondToEverything(new ApiResponse { IsSuccess = false, StatusCode = ResponseCode.InternalServerError, Content = IpJson });

        IpInfoData? result = await CreateSut().RetrieveIpInfoAsync();

        result.ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task RetrieveIpInfoAsync_ShouldReturnNull_WhenTheResponseHasNoContent(string? content)
    {
        RespondToEverything(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = content });

        IpInfoData? result = await CreateSut().RetrieveIpInfoAsync();

        result.ShouldBeNull();
    }

    private static void ShouldBeEmptyEarnings(EarningsData? result)
    {
        result.ShouldNotBeNull();
        result.HourlyEarnings.Length.ShouldBe(24);
        result.DailyEarnings.Length.ShouldBe(DaysInJuly);
        result.MonthlyEarnings.Length.ShouldBe(12);
        result.HourlyEarnings.Concat(result.DailyEarnings).Concat(result.MonthlyEarnings).ShouldAllBe(value => value == 0.0);
        result.TodaySum.ShouldBe(0.0);
        result.MonthlySum.ShouldBe(0.0);
        result.YearlySum.ShouldBe(0.0);
    }

    private AdapterEVisitorApiProvider CreateSut() => new(_logger, _restClient, _timeProvider);

    private void RespondToEverything(ApiResponse response)
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>()).Returns(response);
    }

    private Task<ApiResponse> ShouldHaveRequested(string url)
    {
        return _restClient.Received(1).ExecuteGetAsync(
            Arg.Is<ApiRequest>(request => request.Url == url
                && request.Method == ApiHttpMethod.GET
                && request.Username == Credentials.Username
                && request.Password == Credentials.ApiKey),
            Arg.Any<CancellationToken>());
    }
}
