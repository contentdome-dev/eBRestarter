using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;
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
        var now = _timeProvider.GetLocalNow().DateTime;
        long nowSeconds = ((DateTimeOffset)now).ToUnixTimeSeconds();
        long monthStartSeconds = ((DateTimeOffset)new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Local)).ToUnixTimeSeconds();
        long yearStartSeconds = ((DateTimeOffset)new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local)).ToUnixTimeSeconds();

        await CreateSut().RetrieveEarningsAsync(Credentials);

        await ShouldHaveRequested(ApiWebLinks.GetHourlyEarnings(_timeProvider));
        await ShouldHaveRequested($"{ApiWebLinks.EarningsThisMonth}{monthStartSeconds}-{nowSeconds}");
        await ShouldHaveRequested($"{ApiWebLinks.EarningsThisMonth}{yearStartSeconds}-{nowSeconds}");
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldIgnoreTheContentOfFailedResponses()
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => new ApiResponse
            {
                IsSuccess = false,
                StatusCode = ResponseCode.InternalServerError,
                Content = call.Arg<ApiRequest>().Url.Contains("earnings_hourly", StringComparison.Ordinal) ? HourlyJson : HistoricalJson,
            });

        var result = await CreateSut().RetrieveEarningsAsync(Credentials);

        ShouldBeEmptyEarnings(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task RetrieveEarningsAsync_ShouldReturnZeros_WhenTheResponsesHaveNoContent(string? content)
    {
        RespondToEverything(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = content });

        var result = await CreateSut().RetrieveEarningsAsync(Credentials);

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

        var result = await CreateSut().RetrieveEarningsAsync(Credentials);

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

        var result = await CreateSut().RetrieveEarningsAsync(Credentials);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task RetrieveIpInfoAsync_ShouldRequestTheIpEndpointWithoutCredentials()
    {
        RespondToEverything(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = IpJson });

        var result = await CreateSut().RetrieveIpInfoAsync();

        result.ShouldBe(new IpInfoData("203.0.113.7", "host.example", "DE", "Germany"));
        await _restClient.Received(1).ExecuteGetAsync(
            Arg.Is<ApiRequest>(request => request.Url == ApiWebLinks.IpLink && request.Method == ApiHttpMethod.GET && request.Username == null && request.Password == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetrieveIpInfoAsync_ShouldReturnNull_WhenTheRequestFailsEvenIfContentIsPresent()
    {
        RespondToEverything(new ApiResponse { IsSuccess = false, StatusCode = ResponseCode.InternalServerError, Content = IpJson });

        var result = await CreateSut().RetrieveIpInfoAsync();

        result.ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task RetrieveIpInfoAsync_ShouldReturnNull_WhenTheResponseHasNoContent(string? content)
    {
        RespondToEverything(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = content });

        var result = await CreateSut().RetrieveIpInfoAsync();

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

    private AdapterEVisitorApiProvider CreateSut() => new(new FakeLogger<AdapterEVisitorApiProvider>(), _restClient, _timeProvider);

    private void RespondToEverything(ApiResponse response) =>
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>()).Returns(response);

    private Task<ApiResponse> ShouldHaveRequested(string url) =>
        _restClient.Received(1).ExecuteGetAsync(
            Arg.Is<ApiRequest>(request => request.Url == url
                && request.Method == ApiHttpMethod.GET
                && request.Username == Credentials.Username
                && request.Password == Credentials.ApiKey),
            Arg.Any<CancellationToken>());
}
