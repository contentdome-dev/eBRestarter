using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using System;
using System.Threading.Tasks;
using Xunit;

using Microsoft.Extensions.Logging.Testing;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Api.Adapters.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Adapters
{
    [Trait("Category", "Unit")]
    public class EVisitorApiProviderTests
    {
        private readonly IRestClient _mockRestClient;
        private readonly FakeLogger<AdapterEVisitorApiProvider> _mockLogger;
        private readonly AdapterEVisitorApiProvider _sut;

        public EVisitorApiProviderTests()
        {
            _mockRestClient = Substitute.For<IRestClient>();
            _mockLogger = new FakeLogger<AdapterEVisitorApiProvider>();

            // A day in January 2026; the historical entries below lie in January and February.
            _sut = new AdapterEVisitorApiProvider(
                _mockLogger,
                _mockRestClient,
                new FakeTimeProvider(new DateTimeOffset(2026, 1, 20, 12, 0, 0, TimeSpan.Zero)));
        }

        private static readonly string HourlyUrlOfTheTestDay = ApiWebLinks.HourlyEarningsOf(new DateOnly(2026, 1, 20));

        [Fact]
        public async Task GetIpInfoAsync_ShouldParseJsonCorrectly_WhenApiReturnsValidData()
        {
            string json = @"{ ""ip"": ""192.168.1.1"", ""host"": ""test.host.com"", ""countryCode"": ""DE"", ""countryName"": ""Germany"" }";

            _mockRestClient
                .ExecuteGetAsync(Arg.Is<ApiRequest>(req => req.Url == ApiWebLinks.IpLink))
                .Returns(new ApiResponse { IsSuccess = true, Content = json });

            IpInfoData? result = await _sut.RetrieveIpInfoAsync();

            result.ShouldNotBeNull();
            result.IpAddress.ShouldBe("192.168.1.1");
            result.Hostname.ShouldBe("test.host.com");
            result.CountryCode.ShouldBe("DE");
            result.CountryName.ShouldBe("Germany");
        }

        [Fact]
        public async Task GetIpInfoAsync_ShouldReturnNull_OnFailureOrInvalidJson()
        {
            _mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(new ApiResponse { IsSuccess = false });

            IpInfoData? resultFail = await _sut.RetrieveIpInfoAsync();

            _mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(new ApiResponse { IsSuccess = true, Content = "Invalid { JSON [" });

            IpInfoData? resultInvalid = await _sut.RetrieveIpInfoAsync();

            resultFail.ShouldBeNull();
            resultInvalid.ShouldBeNull();
        }

        [Fact]
        public async Task GetEarningsAsync_ShouldFetchAndAggregateDataCorrectly()
        {
            ApiCredentials credentials = new("user", "pass");

            _mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(ci => {
                    if (ci.Arg<ApiRequest>().Url == HourlyUrlOfTheTestDay)
                    {
                        return new ApiResponse { IsSuccess = true, Content = @"{""1"": 10.5, ""3"": 20.25}" };
                    }

                    string historicalJson = @"[
                        { ""from_w3c"": ""2026-01-05T00:00:00Z"", ""value"": 100.0 },
                        { ""from_w3c"": ""2026-01-05T12:00:00Z"", ""value"": ""50.5"" },
                        { ""from_w3c"": ""2026-02-15T00:00:00Z"", ""value"": 200.0 }
                    ]";

                    return new ApiResponse { IsSuccess = true, Content = historicalJson };
                });

            EarningsData? result = await _sut.RetrieveEarningsAsync(credentials);

            result.ShouldNotBeNull();
            result.HourlyEarnings[0].ShouldBe(10.5);
            result.HourlyEarnings[2].ShouldBe(20.25);
            result.TodaySum.ShouldBe(30.75);
            result.DailyEarnings[4].ShouldBe(150.5);
            result.DailyEarnings[14].ShouldBe(0.0, "an entry of February is no day of January");
            result.MonthlySum.ShouldBe(150.5);
            result.MonthlyEarnings[0].ShouldBe(150.5);
            result.MonthlyEarnings[1].ShouldBe(200.0);
            result.YearlySum.ShouldBe(350.5);
        }

        [Fact]
        public async Task GetEarningsAsync_ShouldHandleHourlyArrayFallback_Correctly()
        {
            ApiCredentials credentials = new("u", "p");

            _mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(ci => {
                    if (ci.Arg<ApiRequest>().Url == HourlyUrlOfTheTestDay)
                    {
                        return new ApiResponse { IsSuccess = true, Content = @"[15.0, 5.0]" };
                    }
                    return new ApiResponse { IsSuccess = true, Content = "[]" };
                });

            EarningsData? result = await _sut.RetrieveEarningsAsync(credentials);

            result.ShouldNotBeNull();
            result.HourlyEarnings[0].ShouldBe(15.0);
            result.HourlyEarnings[1].ShouldBe(5.0);
            result.TodaySum.ShouldBe(20.0);
        }

        [Fact]
        public async Task GetEarningsAsync_ShouldUseInjectedTimeProvider_WhenProvided()
        {
            DateTimeOffset fixedDate = new(2026, 7, 15, 14, 30, 0, TimeSpan.Zero);
            FakeTimeProvider fakeTime = new(fixedDate);

            AdapterEVisitorApiProvider sut = new(
                _mockLogger,
                _mockRestClient,
                fakeTime);

            ApiCredentials credentials = new("testuser", "testkey");

            string expectedHourlyUrl = ApiWebLinks.HourlyEarningsOf(new DateOnly(2026, 7, 15));

            _mockRestClient
                .ExecuteGetAsync(Arg.Any<ApiRequest>())
                .Returns(ci => {
                    if (ci.Arg<ApiRequest>().Url == expectedHourlyUrl)
                    {
                        return new ApiResponse { IsSuccess = true, Content = @"[25.0]" };
                    }
                    return new ApiResponse { IsSuccess = true, Content = "[]" };
                });

            EarningsData? result = await sut.RetrieveEarningsAsync(credentials);

            result.ShouldNotBeNull();
            result.HourlyEarnings[0].ShouldBe(25.0);
            await _mockRestClient.Received().ExecuteGetAsync(Arg.Is<ApiRequest>(req => req.Url == expectedHourlyUrl));
        }
    }
}
