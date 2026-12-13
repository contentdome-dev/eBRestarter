using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;
using RestSharp;
using RestSharp.Authenticators;
using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;

namespace eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;

public sealed partial class RestSharpClient : IRestClient, IDisposable, IAsyncDisposable
{
    public const string HttpClientName = "eBRestarter.RestSharp";

    public const long MaxAllowedResponseSizeBytes = 10 * 1024 * 1024;

    private const string RateLimitQueueFullErrorMessage = "Client-side outbound rate limit queue is full or rate limit exceeded.";
    private const string RateLimitRemainingHeaderName = "X-Ratelimit-Remaining";
    private const int RemainingRateLimitThreshold = 10;
    private const string RequestExecutionErrorMessage = "An error occurred while executing the HTTP request.";
    private const string RequestTimeoutErrorMessage = "The request has exceeded the time limit";
    private const string ResponsePayloadTooLargeErrorMessage = "Response payload exceeds maximum allowed size limit of 10 MB.";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<RestSharpClient> _logger;
    private readonly long _maxResponseSizeBytes;
    private readonly bool _ownsRateLimiter;
    private readonly RateLimiter _rateLimiter;

    public RestSharpClient(
        ILogger<RestSharpClient> logger,
        IHttpClientFactory httpClientFactory,
        RateLimiter? rateLimiter = null,
        long maxResponseSizeBytes = MaxAllowedResponseSizeBytes)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _maxResponseSizeBytes = maxResponseSizeBytes > 0 ? maxResponseSizeBytes : MaxAllowedResponseSizeBytes;
        _ownsRateLimiter = rateLimiter is null;
        _rateLimiter = rateLimiter ?? CreateDefaultRateLimiter();
    }


    public ApiResponse ExecuteGet(ApiRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        using RateLimitLease lease = _rateLimiter.AttemptAcquire(permitCount: 1);

        if (!lease.IsAcquired)
        {
            LogRateLimitExceeded(request.Url);

            return new ApiResponse
            {
                IsSuccess = false,
                StatusCode = ResponseCode.RequestLimit,
                ErrorMessage = RateLimitQueueFullErrorMessage
            };
        }

        try
        {
            using RestClient client = CreateClient(request);

            RestRequest restRequest = new();

            RestResponse response = client.ExecuteGet(restRequest);

            return MapResponse(response);
        }
        catch (Exception exception)
        {
            LogSynchronousInvocationFailed(exception, request.Url);

            return MapExceptionToResponse(exception);
        }
    }

    public async Task<ApiResponse> ExecuteGetAsync(ApiRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using RateLimitLease lease = await _rateLimiter.AcquireAsync(permitCount: 1, cancellationToken).ConfigureAwait(false);

        if (!lease.IsAcquired)
        {
            LogRateLimitExceeded(request.Url);

            return new ApiResponse
            {
                IsSuccess = false,
                StatusCode = ResponseCode.RequestLimit,
                ErrorMessage = RateLimitQueueFullErrorMessage
            };
        }

        try
        {
            using RestClient client = CreateClient(request);

            RestRequest restRequest = new();

            RestResponse response = await client.ExecuteGetAsync(restRequest, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            return MapResponse(response);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogAsynchronousInvocationFailed(exception, request.Url);

            return MapExceptionToResponse(exception);
        }
    }

    private static ResponseCode CheckRateLimit(RestResponse response)
    {
        HeaderParameter? rateLimitHeader = response.Headers?.FirstOrDefault(header =>
            header.Name.Equals(RateLimitRemainingHeaderName, StringComparison.OrdinalIgnoreCase));

        string? remainingText = rateLimitHeader?.Value?.ToString();

        if (int.TryParse(remainingText, out int remaining) && remaining <= RemainingRateLimitThreshold)
        {
            return ResponseCode.RequestLimit;
        }

        return ResponseCode.Success;
    }

    private RestClient CreateClient(ApiRequest request)
    {
        RestClientOptions options = new(request.Url)
        {
            Timeout = TimeSpan.FromSeconds(request.TimeoutSeconds)
        };

        if (!string.IsNullOrWhiteSpace(request.Username) && !string.IsNullOrWhiteSpace(request.Password))
        {
            options.Authenticator = new HttpBasicAuthenticator(request.Username, request.Password);
        }

        HttpClient pooledHttpClient = _httpClientFactory.CreateClient(HttpClientName);

        return new RestClient(pooledHttpClient, options, disposeHttpClient: false);
    }

    private static ApiResponse MapExceptionToResponse(Exception exception)
    {
        Exception effectiveException = exception;

        if (exception is AggregateException aggregate && aggregate.InnerExceptions.Count == 1)
        {
            effectiveException = aggregate.InnerExceptions[0];
        }

        if (effectiveException is TimeoutException or TaskCanceledException or TimeoutRejectedException)
        {
            return CreateErrorResponse(ResponseCode.HTTPTimeout, RequestTimeoutErrorMessage);
        }

        if (effectiveException is BrokenCircuitException)
        {
            return CreateErrorResponse(ResponseCode.NoConnectionToServer, RequestExecutionErrorMessage);
        }

        if (effectiveException is HttpRequestException httpException)
        {
            if (MatchesHttpStatus(httpException, HttpStatusCode.TooManyRequests))
            {
                return CreateErrorResponse(ResponseCode.HttpRE429, RequestExecutionErrorMessage);
            }

            if (MatchesHttpStatus(httpException, HttpStatusCode.Unauthorized))
            {
                return CreateErrorResponse(ResponseCode.HttpRE401, RequestExecutionErrorMessage);
            }
        }

        return CreateErrorResponse(ResponseCode.GeneralExceptionError, RequestExecutionErrorMessage);
    }

    private static bool MatchesHttpStatus(HttpRequestException httpException, HttpStatusCode statusCode)
    {
        if (httpException.StatusCode == statusCode)
        {
            return true;
        }

        string numericCode = ((int)statusCode).ToString(CultureInfo.InvariantCulture);
        return httpException.Message.Contains(numericCode, StringComparison.OrdinalIgnoreCase);
    }

    private static ApiResponse CreateErrorResponse(ResponseCode statusCode, string errorMessage)
    {
        return new ApiResponse
        {
            IsSuccess = false,
            StatusCode = statusCode,
            ErrorMessage = errorMessage
        };
    }

    private ApiResponse MapResponse(RestResponse response)
    {
        if (response.ContentLength > _maxResponseSizeBytes || (response.RawBytes != null && response.RawBytes.Length > _maxResponseSizeBytes) || (response.Content != null && response.Content.Length > _maxResponseSizeBytes))
        {
            string requestUri = response.ResponseUri?.ToString() ?? "Unknown";

            long payloadSize = response.ContentLength
                ?? response.RawBytes?.Length
                ?? response.Content?.Length
                ?? 0;

            LogResponsePayloadTooLarge(requestUri, payloadSize);

            return new ApiResponse
            {
                IsSuccess = false,
                StatusCode = ResponseCode.Error,
                ErrorMessage = ResponsePayloadTooLargeErrorMessage
            };
        }

        if (response.IsSuccessful)
        {
            ResponseCode rateCode = CheckRateLimit(response);

            return new ApiResponse
            {
                IsSuccess = true,
                Content = response.Content,
                StatusCode = rateCode
            };
        }

        if (response.ResponseStatus == ResponseStatus.TimedOut || response.ErrorException is TimeoutException or TimeoutRejectedException)
        {
            LogRequestTimedOut(response.Request.Resource);

            return new ApiResponse
            {
                IsSuccess = false,
                StatusCode = ResponseCode.HTTPTimeout,
                ErrorMessage = RequestTimeoutErrorMessage
            };
        }

        if (response.ErrorException is BrokenCircuitException)
        {
            LogApiErrorResponse(response.StatusCode, response.ErrorMessage);

            return new ApiResponse
            {
                IsSuccess = false,
                StatusCode = ResponseCode.NoConnectionToServer,
                ErrorMessage = RequestExecutionErrorMessage
            };
        }

        ResponseCode errorCode = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => ResponseCode.HttpRE401,
            HttpStatusCode.NotFound => ResponseCode.NotFound,
            HttpStatusCode.TooManyRequests => ResponseCode.HttpRE429,
            HttpStatusCode.InternalServerError => ResponseCode.InternalServerError,
            HttpStatusCode.RequestTimeout => ResponseCode.HTTPTimeout,
            HttpStatusCode.GatewayTimeout => ResponseCode.HTTPTimeout,
            _ => ResponseCode.NoConnectionToServer
        };

        LogApiErrorResponse(response.StatusCode, response.ErrorMessage);

        return new ApiResponse
        {
            IsSuccess = false,
            StatusCode = errorCode,
            ErrorMessage = response.ErrorMessage ?? response.StatusDescription
        };
    }

    private static TokenBucketRateLimiter CreateDefaultRateLimiter()
    {
        return new(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 30,
            TokensPerPeriod = 30,
            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
            QueueLimit = 100,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        });
    }

    public void Dispose()
    {
        if (_ownsRateLimiter)
        {
            _rateLimiter.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_ownsRateLimiter)
        {
            await _rateLimiter.DisposeAsync().ConfigureAwait(false);
        }
    }


    [LoggerMessage(
        EventId = LogEventIds.Api.ApiRequestFailed,
        Level = LogLevel.Error,
        Message = "Error during synchronous API invocation: {Url}")]
    private partial void LogSynchronousInvocationFailed(Exception exception, string url);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiAsyncRequestFailed,
        Level = LogLevel.Error,
        Message = "Error during asynchronous API invocation: {Url}")]
    private partial void LogAsynchronousInvocationFailed(Exception exception, string url);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiRateLimited,
        Level = LogLevel.Warning,
        Message = "Outbound API rate limit exceeded or queue full for {Url}")]
    private partial void LogRateLimitExceeded(string url);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiResponsePayloadTooLarge,
        Level = LogLevel.Warning,
        Message = "Response payload for {Url} exceeds allowed limit: {Bytes} bytes")]
    private partial void LogResponsePayloadTooLarge(string url, long bytes);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiRequestTimedOut,
        Level = LogLevel.Warning,
        Message = "API error: local timeout at {Resource}")]
    private partial void LogRequestTimedOut(string? resource);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiErrorResponse,
        Level = LogLevel.Warning,
        Message = "API error: {StatusCode} - {ErrorMessage}")]
    private partial void LogApiErrorResponse(HttpStatusCode statusCode, string? errorMessage);
}

