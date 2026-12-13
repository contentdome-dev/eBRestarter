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

    public static TheoryData<Exception, ApiErrorKind, HttpStatusCode?, string> FactoryFailures => new()
    {
        { new TimeoutException(), ApiErrorKind.Timeout, null, TimeoutErrorMessage },
        { new TaskCanceledException(), ApiErrorKind.Timeout, null, TimeoutErrorMessage },
        { new TimeoutRejectedException(), ApiErrorKind.Timeout, null, TimeoutErrorMessage },
        { new AggregateException(new TimeoutException()), ApiErrorKind.Timeout, null, TimeoutErrorMessage },
        { new AggregateException(new TimeoutException(), new TimeoutException()), ApiErrorKind.UnexpectedError, null, GeneralErrorMessage },
        { new BrokenCircuitException(), ApiErrorKind.ConnectionFailed, null, GeneralErrorMessage },
        { new HttpRequestException("Too many", null, HttpStatusCode.TooManyRequests), ApiErrorKind.RateLimited, HttpStatusCode.TooManyRequests, GeneralErrorMessage },
        { new HttpRequestException("Response status code 429"), ApiErrorKind.RateLimited, HttpStatusCode.TooManyRequests, GeneralErrorMessage },
        { new HttpRequestException("Denied", null, HttpStatusCode.Unauthorized), ApiErrorKind.HttpError, HttpStatusCode.Unauthorized, GeneralErrorMessage },
        { new HttpRequestException("Response status code 401"), ApiErrorKind.HttpError, HttpStatusCode.Unauthorized, GeneralErrorMessage },
        { new HttpRequestException("Gateway", null, HttpStatusCode.BadGateway), ApiErrorKind.HttpError, HttpStatusCode.BadGateway, GeneralErrorMessage },
        { new InvalidOperationException("broken"), ApiErrorKind.UnexpectedError, null, GeneralErrorMessage },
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
        result.ErrorKind.ShouldBe(ApiErrorKind.UnexpectedError);
        result.HttpStatusCode.ShouldBeNull();
        result.ErrorMessage.ShouldBe(GeneralErrorMessage);
    }

    [Theory]
    [MemberData(nameof(FactoryFailures))]
    public async Task ExecuteGetAsync_ShouldMapAnExceptionToAStatusCode(Exception failure, ApiErrorKind expectedErrorKind, HttpStatusCode? expectedHttpStatusCode, string expectedMessage)
    {
        _httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => throw failure);
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.ErrorKind.ShouldBe(expectedErrorKind);
        result.HttpStatusCode.ShouldBe(expectedHttpStatusCode);
        result.ErrorMessage.ShouldBe(expectedMessage);
    }

    [Fact]
    public void ExecuteGet_ShouldMapAnExceptionToAStatusCode()
    {
        _httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_ => throw new HttpRequestException("Too many", null, HttpStatusCode.TooManyRequests));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = sut.ExecuteGet(Request());

        result.IsSuccess.ShouldBeFalse();
        result.ErrorKind.ShouldBe(ApiErrorKind.RateLimited);
        result.HttpStatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("10", true)]
    [InlineData("0", true)]
    [InlineData("11", false)]
    [InlineData("many", false)]
    public async Task ExecuteGetAsync_ShouldWarnAboutTheRateLimit_WhenTenOrFewerRequestsRemain(string remaining, bool expectedWarning)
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
        result.HttpStatusCode.ShouldBe(HttpStatusCode.OK);
        result.ErrorKind.ShouldBe(ApiErrorKind.None);
        result.IsRateLimitWarning.ShouldBe(expectedWarning);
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
        result.ErrorKind.ShouldBe(ApiErrorKind.PayloadTooLarge);
        result.HttpStatusCode.ShouldBe(HttpStatusCode.OK);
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
        result.ErrorKind.ShouldBe(ApiErrorKind.HttpError);
        result.HttpStatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        result.ErrorMessage.ShouldBe("Custom Reason");
    }

    [Fact]
    public async Task ExecuteGetAsync_ShouldReportTheTransportError_WhenNoResponseArrives()
    {
        UseHandler(new RecordingHttpMessageHandler(_ => throw new HttpRequestException("connection refused")));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.ErrorKind.ShouldBe(ApiErrorKind.ConnectionFailed);
        result.HttpStatusCode.ShouldBeNull();
        result.ErrorMessage.ShouldBe("connection refused");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ApiErrorKind.HttpError)]
    [InlineData(HttpStatusCode.TooManyRequests, ApiErrorKind.RateLimited)]
    [InlineData(HttpStatusCode.RequestTimeout, ApiErrorKind.Timeout)]
    [InlineData(HttpStatusCode.GatewayTimeout, ApiErrorKind.Timeout)]
    [InlineData(HttpStatusCode.NotFound, ApiErrorKind.HttpError)]
    [InlineData(HttpStatusCode.Forbidden, ApiErrorKind.HttpError)]
    public async Task ExecuteGetAsync_ShouldMapTheHttpStatusOfAFailedResponse(HttpStatusCode statusCode, ApiErrorKind expectedErrorKind)
    {
        UseHandler(RecordingHttpMessageHandler.Returning(statusCode, "failure"));
        using RestSharpClient sut = new(new FakeLogger<RestSharpClient>(), _httpClientFactory);

        ApiResponse result = await sut.ExecuteGetAsync(Request(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.HttpStatusCode.ShouldBe(statusCode);
        result.ErrorKind.ShouldBe(expectedErrorKind);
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
        result.ErrorKind.ShouldBe(ApiErrorKind.RateLimited);
        result.HttpStatusCode.ShouldBeNull();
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
        result.ErrorKind.ShouldBe(ApiErrorKind.RateLimited);
        result.HttpStatusCode.ShouldBeNull();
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
