using System.Net;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Shouldly;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;
using eBRestarter.XUnit.Test.MutationTests.Infrastructure.TestDoubles;
using System.Net.Http.Headers;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Api;

/// <summary>
/// The HTTP client of the factory answers in-process; the URLs below are never resolved.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class RestSharpClientMutationTests
{
    private const string GeneralErrorMessage = "An error occurred while executing the HTTP request.";
    private const string RateLimitErrorMessage = "Client-side outbound rate limit queue is full or rate limit exceeded.";
    private const string RequestUrl = "https://api.test.invalid/earnings";
    private const string TimeoutErrorMessage = "The request has exceeded the time limit";

    private readonly IHttpClientFactory _httpClientFactory = Substitute.For<IHttpClientFactory>();

    public static TheoryData<Exception, ResponseCode, string> FactoryFailures => new()
    {
        { new TimeoutException(), ResponseCode.HTTPTimeout, TimeoutErrorMessage },
        { new TaskCanceledException(), ResponseCode.HTTPTimeout, TimeoutErrorMessage },
        { new TimeoutRejectedException(), ResponseCode.HTTPTimeout, TimeoutErrorMessage },
        { new AggregateException(new TimeoutException()), ResponseCode.HTTPTimeout, TimeoutErrorMessage },
        { new AggregateException(new TimeoutException(), new TimeoutException()), ResponseCode.GeneralExceptionError, GeneralErrorMessage },
        { new BrokenCircuitException(), ResponseCode.NoConnectionToServer, GeneralErrorMessage },
        { new HttpRequestException("Too many", null, HttpStatusCode.TooManyRequests), ResponseCode.HttpRE429, GeneralErrorMessage },
        { new HttpRequestException("Response status code 429"), ResponseCode.HttpRE429, GeneralErrorMessage },
        { new HttpRequestException("Denied", null, HttpStatusCode.Unauthorized), ResponseCode.HttpRE401, GeneralErrorMessage },
        { new HttpRequestException("Response status code 401"), ResponseCode.HttpRE401, GeneralErrorMessage },
        { new HttpRequestException("Gateway", null, HttpStatusCode.BadGateway), ResponseCode.GeneralExceptionError, GeneralErrorMessage },
        { new InvalidOperationException("broken"), ResponseCode.GeneralExceptionError, GeneralErrorMessage },
    };

    [Fact]
    public void ExecuteGet_ShouldThrowArgumentNullException_WhenTheRequestIsNull()
    {
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        Should.Throw<ArgumentNullException>(() => sut.ExecuteGet(null!));
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldThrowArgumentNullException_WhenTheRequestIsNull()
    {
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        await Should.ThrowAsync<ArgumentNullException>(() => sut.ExecuteGetAsync(null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ExecuteGet_ShouldReturnAGeneralError_WhenTheUrlIsInvalid()
    {
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = sut.ExecuteGet(new ApiRequest { Url = "http://invalid uri with spaces:unreachable", TimeoutSeconds = 1 });

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(ResponseCode.GeneralExceptionError);
        result.ErrorMessage.ShouldBe(GeneralErrorMessage);
    }

    [Theory]
    [MemberData(nameof(FactoryFailures))]
    public async Task ExecuteGetAsync_ShouldMapAnExceptionToAStatusCode(Exception failure, ResponseCode expectedCode, string expectedMessage)
    {
        _httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => throw failure);
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(expectedCode);
        result.ErrorMessage.ShouldBe(expectedMessage);
    }

    [Fact]
    public void ExecuteGet_ShouldMapAnExceptionToAStatusCode()
    {
        _httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => throw new HttpRequestException("Too many", null, HttpStatusCode.TooManyRequests));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = sut.ExecuteGet(Request());

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(ResponseCode.HttpRE429);
    }

    [Theory]
    [InlineData("10", ResponseCode.RequestLimit)]
    [InlineData("0", ResponseCode.RequestLimit)]
    [InlineData("11", ResponseCode.Success)]
    [InlineData("many", ResponseCode.Success)]
    public async Task ExecuteGetAsync_ShouldWarnAboutTheRateLimit_WhenTenOrFewerRequestsRemain(string remaining, ResponseCode expectedCode)
    {
        UseHandler(new RecordingHttpMessageHandler(_ =>
        {
            HttpResponseMessage response = new(HttpStatusCode.OK) { Content = new StringContent("ok") };
            response.Headers.Add("X-Ratelimit-Remaining", remaining);
            return response;
        }));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.StatusCode.ShouldBe(expectedCode);
        result.Content.ShouldBe("ok");
    }

    [Theory]
    [InlineData("user", "")]
    [InlineData("user", "   ")]
    [InlineData("", "key")]
    [InlineData(null, "key")]
    [InlineData("user", null)]
    public async Task ExecuteGetAsync_ShouldNotAuthenticate_WhenUsernameOrPasswordIsMissing(string? username, string? password)
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "ok");
        UseHandler(handler);
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        await sut.ExecuteGetAsync(Request(username, password), TestContext.Current.CancellationToken);

        handler.Requests.ShouldHaveSingleItem().Headers.Authorization.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldAuthenticateWithBasicAuth_WhenUsernameAndPasswordAreSet()
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "ok");
        UseHandler(handler);
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        await sut.ExecuteGetAsync(Request("user", "pass"), TestContext.Current.CancellationToken);

        AuthenticationHeaderValue? authorization = handler.Requests.ShouldHaveSingleItem().Headers.Authorization;
        authorization.ShouldNotBeNull();
        authorization.Scheme.ShouldBe("Basic");
        authorization.Parameter.ShouldBe(Convert.ToBase64String(Encoding.UTF8.GetBytes("user:pass")));
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldKeepThePooledHttpClientUsable()
    {
        using HttpClient httpClient = new(RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "ok"));
        _httpClientFactory.CreateClient(Arg.Any<string>()).Returns(httpClient);
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);
        ApiResponse second = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        second.IsSuccess.ShouldBeTrue();
        second.Content.ShouldBe("ok");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ExecuteGetAsync_ShouldFallBackToTheDefaultSizeLimit_WhenTheConfiguredLimitIsNotPositive(long maxResponseSizeBytes)
    {
        UseHandler(RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, new string('x', 100)));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory, maxResponseSizeBytes: maxResponseSizeBytes);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecuteGetAsync_ShouldAcceptAResponse_WhenItHasExactlyTheMaximumSize(bool announceLength)
    {
        UseHandler(new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = Body(new string('x', 50), announceLength) }));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory, maxResponseSizeBytes: 50);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Content!.Length.ShouldBe(50);
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldRejectAResponse_WhenOnlyItsBytesExceedTheMaximumSize()
    {
        UseHandler(new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = Body(new string('ä', 30), announceLength: false) }));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory, maxResponseSizeBytes: 50);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(ResponseCode.Error);
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldReportTheStatusDescription_WhenTheServerAnswersWithAnError()
    {
        UseHandler(new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            ReasonPhrase = "Custom Reason",
            Content = new StringContent("failure"),
        }));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(ResponseCode.InternalServerError);
        result.ErrorMessage.ShouldBe("Custom Reason");
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldReportTheTransportError_WhenNoResponseArrives()
    {
        UseHandler(new RecordingHttpMessageHandler(_ => throw new HttpRequestException("connection refused")));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(ResponseCode.NoConnectionToServer);
        result.ErrorMessage.ShouldBe("connection refused");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ResponseCode.HttpRE401)]
    [InlineData(HttpStatusCode.TooManyRequests, ResponseCode.HttpRE429)]
    [InlineData(HttpStatusCode.RequestTimeout, ResponseCode.HTTPTimeout)]
    [InlineData(HttpStatusCode.GatewayTimeout, ResponseCode.HTTPTimeout)]
    [InlineData(HttpStatusCode.NotFound, ResponseCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden, ResponseCode.NoConnectionToServer)]
    public async Task ExecuteGetAsync_ShouldMapTheHttpStatusOfAFailedResponse(HttpStatusCode statusCode, ResponseCode expectedCode)
    {
        UseHandler(RecordingHttpMessageHandler.Returning(statusCode, "failure"));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(expectedCode);
    }

    [Fact]
    public async Task Dispose_ShouldLeaveAnInjectedRateLimiterUsable()
    {
        using ConcurrencyLimiter rateLimiter = new(new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 });
        RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory, rateLimiter);

        sut.Dispose();
        await sut.DisposeAsync();

        using RateLimitLease lease = rateLimiter.AttemptAcquire();
        lease.IsAcquired.ShouldBeTrue();
    }

    [Fact]
    public void ExecuteGet_ShouldRejectTheRequestWithoutSendingIt_WhenNoPermitIsAvailable()
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "ok");
        UseHandler(handler);
        using ConcurrencyLimiter rateLimiter = new(new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 });
        using RateLimitLease heldPermit = rateLimiter.AttemptAcquire();
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory, rateLimiter);

        ApiResponse result = sut.ExecuteGet(Request());

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(ResponseCode.RequestLimit);
        result.ErrorMessage.ShouldBe(RateLimitErrorMessage);
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldRejectTheRequestWithoutSendingIt_WhenNoPermitIsAvailable()
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "ok");
        UseHandler(handler);
        using ConcurrencyLimiter rateLimiter = new(new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 });
        using RateLimitLease heldPermit = rateLimiter.AttemptAcquire();
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory, rateLimiter);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(ResponseCode.RequestLimit);
        result.ErrorMessage.ShouldBe(RateLimitErrorMessage);
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public void Dispose_ShouldReleaseTheOwnRateLimiter()
    {
        UseHandler(RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "ok"));
        RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        sut.Dispose();

        Should.Throw<ObjectDisposedException>(() => sut.ExecuteGet(Request()));
    }

    [Fact]
    public async Task DisposeAsync_ShouldReleaseTheOwnRateLimiter()
    {
        UseHandler(RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "ok"));
        RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        await sut.DisposeAsync();

        await Should.ThrowAsync<ObjectDisposedException>(() => sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken));
    }

    private static HttpContent Body(string text, bool announceLength)
    {
        ByteArrayContent content = new(Encoding.UTF8.GetBytes(text));

        if (!announceLength)
        {
            content.Headers.ContentLength = null;
        }

        return content;
    }

    private static ApiRequest Request(string? username = null, string? password = null)
    {
        return new()
        {
            Url = RequestUrl,
            Username = username,
            Password = password,
            TimeoutSeconds = 30,
        };
    }

    private void UseHandler(HttpMessageHandler handler)
    {
        _httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
    }
}
