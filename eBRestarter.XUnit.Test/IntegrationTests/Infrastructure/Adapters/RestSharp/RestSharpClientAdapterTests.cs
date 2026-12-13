using Microsoft.Extensions.Logging;
using NSubstitute;
using System.Net;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;
using Microsoft.Extensions.Logging.Testing;
using Polly.CircuitBreaker;
using Polly.Timeout;
using System.Net.Http;
using System.Linq;
using Shouldly;
using System;
using System.Threading.RateLimiting;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.XUnit.Test.IntegrationTests.Infrastructure.Adapters.RestSharp
{
    [Trait("Category", "Integration")]
    public class RestSharpClientAdapterTests : IDisposable
    {
        // On a cold start, the first request can take more than 5 seconds. The timeout tests use their own values.
        private const int RequestTimeoutSeconds = 30;

        private readonly FakeLogger<RestSharpClient> _loggerMock;
        private readonly RestSharpClient _sut;
        private readonly WireMockServer _server;

        public RestSharpClientAdapterTests()
        {
            _loggerMock = new FakeLogger<RestSharpClient>();
            IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
            httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient());

            _sut = new RestSharpClient(_loggerMock, httpClientFactory);

            _server = WireMockServer.Start();
        }

        [Fact]
        public async Task ExecuteGetAsync_Success_ReturnsSuccessAndContent()
        {
            _server.Given(Request.Create().WithPath("/test").UsingGet())
                   .RespondWith(Response.Create()
                       .WithStatusCode(200)
                       .WithBody("Test Content"));

            ApiRequest requestModel = new()
            {
                Url = $"{_server.Urls[0]}/test",
                TimeoutSeconds = RequestTimeoutSeconds
            };

            ApiResponse result = await _sut.ExecuteGetAsync(requestModel);

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpStatusCode.OK, result.HttpStatusCode);
            Assert.Equal(ApiErrorKind.None, result.ErrorKind);
            Assert.False(result.IsRateLimitWarning);
            Assert.Equal("Test Content", result.Content);
        }

        [Fact]
        public async Task ExecuteGetAsync_WithRateLimitWarning_ReturnsRequestLimitCode()
        {
            _server.Given(Request.Create().WithPath("/ratelimit").UsingGet())
                   .RespondWith(Response.Create()
                       .WithStatusCode(200)
                       .WithHeader("X-Ratelimit-Remaining", "5")
                       .WithBody("OK"));

            ApiRequest requestModel = new() { Url = $"{_server.Urls[0]}/ratelimit", TimeoutSeconds = RequestTimeoutSeconds };

            ApiResponse result = await _sut.ExecuteGetAsync(requestModel);

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpStatusCode.OK, result.HttpStatusCode);
            Assert.Equal(ApiErrorKind.None, result.ErrorKind);
            Assert.True(result.IsRateLimitWarning);
        }

        [Fact]
        public async Task ExecuteGetAsync_Http401_ReturnsMappedErrorCode()
        {
            _server.Given(Request.Create().WithPath("/unauthorized").UsingGet())
                   .RespondWith(Response.Create().WithStatusCode(401));

            ApiRequest requestModel = new() { Url = $"{_server.Urls[0]}/unauthorized", TimeoutSeconds = RequestTimeoutSeconds };

            ApiResponse result = await _sut.ExecuteGetAsync(requestModel);

            Assert.False(result.IsSuccess);
            Assert.Equal(HttpStatusCode.Unauthorized, result.HttpStatusCode);
            Assert.Equal(ApiErrorKind.HttpError, result.ErrorKind);

            VerifyLoggerWarningWasCalled();
        }

        [Fact]
        public async Task ExecuteGetAsync_WithBasicAuth_SendsCredentials()
        {
            _server.Given(
                Request.Create()
                    .WithPath("/auth")
                    .UsingGet()
                    .WithHeader("Authorization", "Basic dXNlcjpwYXNz")
            ).RespondWith(Response.Create().WithStatusCode(200));

            ApiRequest requestModel = new()
            {
                Url = $"{_server.Urls[0]}/auth",
                TimeoutSeconds = RequestTimeoutSeconds,
                Username = "user",
                Password = "pass"
            };

            ApiResponse result = await _sut.ExecuteGetAsync(requestModel);

            Assert.True(result.IsSuccess, "The request failed, indicating that the Authorization header was missing or improperly formatted.");
        }

        [Fact]
        public async Task ExecuteGetAsync_Timeout_ReturnsMappedTimeoutCode()
        {
            _server.Given(Request.Create().WithPath("/timeout").UsingGet())
                   .RespondWith(Response.Create()
                       .WithStatusCode(200)
                       .WithDelay(TimeSpan.FromSeconds(6)));

            ApiRequest requestModel = new() { Url = $"{_server.Urls[0]}/timeout", TimeoutSeconds = 1 };

            ApiResponse result = await _sut.ExecuteGetAsync(requestModel);

            Assert.False(result.IsSuccess);
            Assert.True(result.ErrorKind == ApiErrorKind.Timeout || result.ErrorKind == ApiErrorKind.UnexpectedError);
        }

        [Fact]
        public async Task ExecuteGetAsync_WithCancelledToken_ThrowsOperationCanceledException()
        {
            using CancellationTokenSource cts = new();
            await cts.CancelAsync();

            ApiRequest requestModel = new()
            {
                Url = $"{_server.Urls[0]}/cancelled-test",
                TimeoutSeconds = RequestTimeoutSeconds
            };

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sut.ExecuteGetAsync(requestModel, cts.Token));
        }

        [Fact]
        public async Task ExecuteGetAsync_WhenTokenCancelledDuringDelay_ThrowsOperationCanceledException()
        {
            _server.Given(Request.Create().WithPath("/slow-cancel").UsingGet())
                   .RespondWith(Response.Create()
                       .WithStatusCode(200)
                       .WithBody("Slow Content")
                       .WithDelay(TimeSpan.FromSeconds(5)));

            using CancellationTokenSource cts = new();
            cts.CancelAfter(TimeSpan.FromMilliseconds(200));

            ApiRequest requestModel = new()
            {
                Url = $"{_server.Urls[0]}/slow-cancel",
                TimeoutSeconds = 10
            };

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sut.ExecuteGetAsync(requestModel, cts.Token));
        }

        [Fact]
        public void ExecuteGet_SyncCall_Success_ReturnsSuccessAndContent()
        {
            _server.Given(Request.Create().WithPath("/sync-test").UsingGet())
                   .RespondWith(Response.Create().WithStatusCode(200).WithBody("Sync Content"));

            ApiRequest requestModel = new() { Url = $"{_server.Urls[0]}/sync-test", TimeoutSeconds = RequestTimeoutSeconds };

            ApiResponse result = _sut.ExecuteGet(requestModel);

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpStatusCode.OK, result.HttpStatusCode);
            Assert.Equal(ApiErrorKind.None, result.ErrorKind);
            Assert.Equal("Sync Content", result.Content);
        }

        [Fact]
        public async Task ExecuteGetAsync_BurstExceedingRateLimit_ReturnsRequestLimitCodeAndRecovers()
        {
            _server.Given(Request.Create().WithPath("/rate-test").UsingGet())
                   .RespondWith(Response.Create().WithStatusCode(200).WithBody("Rate Content"));

            IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
            httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient());

            // No timer refills the bucket between the requests, so the third request is limited however long the first
            // requests take on a cold start. The test refills the bucket itself after the replenishment period.
            using TokenBucketRateLimiter strictLimiter = new(new TokenBucketRateLimiterOptions
            {
                TokenLimit = 2,
                TokensPerPeriod = 2,
                ReplenishmentPeriod = TimeSpan.FromMilliseconds(400),
                QueueLimit = 0,
                AutoReplenishment = false
            });

            using RestSharpClient clientWithLimiter = new(_loggerMock, httpClientFactory, strictLimiter);
            ApiRequest request = new() { Url = $"{_server.Urls[0]}/rate-test", TimeoutSeconds = RequestTimeoutSeconds };

            ApiResponse firstResult = await clientWithLimiter.ExecuteGetAsync(request, TestContext.Current.CancellationToken);
            ApiResponse secondResult = await clientWithLimiter.ExecuteGetAsync(request, TestContext.Current.CancellationToken);

            ApiResponse rateLimitedResult = await clientWithLimiter.ExecuteGetAsync(request, TestContext.Current.CancellationToken);

            firstResult.IsSuccess.ShouldBeTrue();
            secondResult.IsSuccess.ShouldBeTrue();
            rateLimitedResult.IsSuccess.ShouldBeFalse();
            rateLimitedResult.ErrorKind.ShouldBe(ApiErrorKind.RateLimited);
            rateLimitedResult.HttpStatusCode.ShouldBeNull();

            await Task.Delay(450, TestContext.Current.CancellationToken);
            strictLimiter.TryReplenish().ShouldBeTrue();
            ApiResponse recoveredResult = await clientWithLimiter.ExecuteGetAsync(request, TestContext.Current.CancellationToken);

            recoveredResult.IsSuccess.ShouldBeTrue();
        }

        [Fact]
        public void ExecuteGet_SyncCall_BurstExceedingRateLimit_ReturnsRequestLimitCode()
        {
            _server.Given(Request.Create().WithPath("/sync-rate-test").UsingGet())
                   .RespondWith(Response.Create().WithStatusCode(200).WithBody("Sync Content"));

            IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
            httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient());

            using TokenBucketRateLimiter strictLimiter = new(new TokenBucketRateLimiterOptions
            {
                TokenLimit = 1,
                TokensPerPeriod = 1,
                ReplenishmentPeriod = TimeSpan.FromMilliseconds(500),
                QueueLimit = 0,
                AutoReplenishment = false
            });

            using RestSharpClient clientWithLimiter = new(_loggerMock, httpClientFactory, strictLimiter);
            ApiRequest request = new() { Url = $"{_server.Urls[0]}/sync-rate-test", TimeoutSeconds = RequestTimeoutSeconds };

            ApiResponse firstResult = clientWithLimiter.ExecuteGet(request);

            ApiResponse secondResult = clientWithLimiter.ExecuteGet(request);

            firstResult.IsSuccess.ShouldBeTrue();
            secondResult.IsSuccess.ShouldBeFalse();
            secondResult.ErrorKind.ShouldBe(ApiErrorKind.RateLimited);
            secondResult.HttpStatusCode.ShouldBeNull();
        }

        [Fact]
        public async Task ExecuteGetAsync_ResponseExceedingMaxAllowedSize_ReturnsError()
        {
            _server.Given(Request.Create().WithPath("/huge-payload").UsingGet())
                   .RespondWith(Response.Create()
                       .WithStatusCode(200)
                       .WithBody(new string('X', 100)));

            IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
            httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient());

            using RestSharpClient clientWithStrictSize = new(
                _loggerMock,
                httpClientFactory,
                rateLimiter: null,
                maxResponseSizeBytes: 50);

            ApiRequest requestModel = new()
            {
                Url = $"{_server.Urls[0]}/huge-payload",
                TimeoutSeconds = RequestTimeoutSeconds
            };

            ApiResponse result = await clientWithStrictSize.ExecuteGetAsync(requestModel, TestContext.Current.CancellationToken);

            result.IsSuccess.ShouldBeFalse();
            result.ErrorKind.ShouldBe(ApiErrorKind.PayloadTooLarge);
        }

        [Fact]
        public async Task ExecuteGetAsync_WhenExceptionOccurs_ReturnsSanitizedErrorMessageWithoutLeakingExceptionDetails()
        {
            ApiRequest requestModel = new()
            {
                Url = "http://invalid uri with spaces:unreachable",
                TimeoutSeconds = 1
            };

            ApiResponse result = await _sut.ExecuteGetAsync(requestModel, TestContext.Current.CancellationToken);

            result.IsSuccess.ShouldBeFalse();
            result.ErrorMessage.ShouldNotBeNull();
            result.ErrorMessage.ShouldNotContain("invalid uri with spaces");
            result.ErrorMessage.ShouldBe("An error occurred while executing the HTTP request.");

            List<FakeLogRecord> loggedErrors = _loggerMock.Collector.GetSnapshot()
                .Where(e => e.Level == LogLevel.Error)
                .ToList();
            loggedErrors.ShouldNotBeEmpty();
            loggedErrors[0].Exception.ShouldNotBeNull();
        }

        private void VerifyLoggerWarningWasCalled()
        {
            List<FakeLogRecord> matchingWarnings = _loggerMock.Collector.GetSnapshot()
                .Where(entry => entry.Level == LogLevel.Warning
                                && entry.Message.Contains("api error", StringComparison.OrdinalIgnoreCase))
                .ToList();

            matchingWarnings.ShouldNotBeEmpty();
        }

        public void Dispose()
        {
            _server.Stop();
            _server.Dispose();
        }

        [Fact]
        public async Task ExecuteGetAsync_WhenPollyTimeoutRejectedExceptionOccurs_ReturnsHttpTimeoutStatus()
        {
            IHttpClientFactory customHttpClientFactory = Substitute.For<IHttpClientFactory>();
            HttpClient throwingClient = new(new ThrowingHttpMessageHandler(new TimeoutRejectedException("Polly timeout triggered")));
            customHttpClientFactory.CreateClient(Arg.Any<string>()).Returns(throwingClient);

            RestSharpClient sut = new(_loggerMock, customHttpClientFactory);
            ApiRequest request = new()
            {
                Url = "http://localhost:5000/api/test",
                TimeoutSeconds = RequestTimeoutSeconds
            };

            ApiResponse result = await sut.ExecuteGetAsync(request, TestContext.Current.CancellationToken);

            result.IsSuccess.ShouldBeFalse();
            result.ErrorKind.ShouldBe(ApiErrorKind.Timeout);
            result.HttpStatusCode.ShouldBeNull();
            result.ErrorMessage.ShouldBe("The request has exceeded the time limit");
        }

        [Fact]
        public async Task ExecuteGetAsync_WhenPollyBrokenCircuitExceptionOccurs_ReturnsNoConnectionToServer()
        {
            IHttpClientFactory customHttpClientFactory = Substitute.For<IHttpClientFactory>();
            HttpClient throwingClient = new(new ThrowingHttpMessageHandler(new BrokenCircuitException("Circuit is open")));
            customHttpClientFactory.CreateClient(Arg.Any<string>()).Returns(throwingClient);

            RestSharpClient sut = new(_loggerMock, customHttpClientFactory);
            ApiRequest request = new()
            {
                Url = "http://localhost:5000/api/test",
                TimeoutSeconds = RequestTimeoutSeconds
            };

            ApiResponse result = await sut.ExecuteGetAsync(request, TestContext.Current.CancellationToken);

            result.IsSuccess.ShouldBeFalse();
            result.ErrorKind.ShouldBe(ApiErrorKind.ConnectionFailed);
            result.HttpStatusCode.ShouldBeNull();
            result.ErrorMessage.ShouldBe("An error occurred while executing the HTTP request.");
        }

        private sealed class ThrowingHttpMessageHandler : HttpMessageHandler
        {
            private readonly Exception _exceptionToThrow;

            public ThrowingHttpMessageHandler(Exception exceptionToThrow)
            {
                _exceptionToThrow = exceptionToThrow;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromException<HttpResponseMessage>(_exceptionToThrow);
            }
        }
    }
}
