using eBRestarter.Infrastructure.Api.BehavioralComponents.Extensions;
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

        if (lease.IsAcquired is false)
        {
            _logger.LogRateLimitExceeded(request.Url);

            return new ApiResponse
            {
                IsSuccess = false,
                HttpStatusCode = null,
                ErrorKind = ApiErrorKind.RateLimited,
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
            _logger.LogSynchronousInvocationFailed(exception, request.Url);

            return MapExceptionToResponse(exception);
        }
    }

    public async Task<ApiResponse> ExecuteGetAsync(ApiRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using RateLimitLease lease = await _rateLimiter.AcquireAsync(permitCount: 1, cancellationToken).ConfigureAwait(false);

        if (lease.IsAcquired is false)
        {
            _logger.LogRateLimitExceeded(request.Url);

            return new ApiResponse
            {
                IsSuccess = false,
                HttpStatusCode = null,
                ErrorKind = ApiErrorKind.RateLimited,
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
            _logger.LogAsynchronousInvocationFailed(exception, request.Url);

            return MapExceptionToResponse(exception);
        }
    }

    private static bool IsNearRateLimit(RestResponse response)
    {
        string? remainingText = response.GetHeaderValue(RateLimitRemainingHeaderName);

        if (int.TryParse(remainingText, CultureInfo.InvariantCulture, out int remaining) is false)
        {
            return false;
        }

        return remaining <= RemainingRateLimitThreshold;
    }

    private static HttpStatusCode? ToNullableHttpStatusCode(HttpStatusCode statusCode)
    {
        return statusCode == 0 ? null : statusCode;
    }

    private RestClient CreateClient(ApiRequest request)
    {
        RestClientOptions options = new(request.Url)
        {
            Timeout = TimeSpan.FromSeconds(request.TimeoutSeconds)
        };

        if (string.IsNullOrWhiteSpace(request.Username) is false && string.IsNullOrWhiteSpace(request.Password) is false)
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
            return CreateErrorResponse(ApiErrorKind.Timeout, RequestTimeoutErrorMessage);
        }

        if (effectiveException is BrokenCircuitException)
        {
            return CreateErrorResponse(ApiErrorKind.ConnectionFailed, RequestExecutionErrorMessage);
        }

        if (effectiveException is HttpRequestException httpException)
        {
            if (MatchesHttpStatus(httpException, HttpStatusCode.TooManyRequests))
            {
                return CreateErrorResponse(ApiErrorKind.RateLimited, RequestExecutionErrorMessage, HttpStatusCode.TooManyRequests);
            }

            if (MatchesHttpStatus(httpException, HttpStatusCode.Unauthorized))
            {
                return CreateErrorResponse(ApiErrorKind.HttpError, RequestExecutionErrorMessage, HttpStatusCode.Unauthorized);
            }

            if (httpException.StatusCode is HttpStatusCode statusCode)
            {
                return CreateErrorResponse(ApiErrorKind.HttpError, RequestExecutionErrorMessage, statusCode);
            }
        }

        return CreateErrorResponse(ApiErrorKind.UnexpectedError, RequestExecutionErrorMessage);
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

    private static ApiResponse CreateErrorResponse(
        ApiErrorKind errorKind,
        string errorMessage,
        HttpStatusCode? httpStatusCode = null)
    {
        return new ApiResponse
        {
            IsSuccess = false,
            HttpStatusCode = httpStatusCode,
            ErrorKind = errorKind,
            ErrorMessage = errorMessage
        };
    }

    private ApiResponse MapResponse(RestResponse response)
    {
        if (response.ContentLength > _maxResponseSizeBytes ||
            (response.RawBytes is not null && response.RawBytes.Length > _maxResponseSizeBytes) ||
            (response.Content is not null && response.Content.Length > _maxResponseSizeBytes))
        {
            string requestUri = response.ResponseUri?.ToString() ?? "Unknown";

            long payloadSize = response.ContentLength
                ?? response.RawBytes?.Length
                ?? response.Content?.Length
                ?? 0;

            _logger.LogResponsePayloadTooLarge(requestUri, payloadSize);

            return new ApiResponse
            {
                IsSuccess = false,
                HttpStatusCode = ToNullableHttpStatusCode(response.StatusCode),
                ErrorKind = ApiErrorKind.PayloadTooLarge,
                ErrorMessage = ResponsePayloadTooLargeErrorMessage
            };
        }

        if (response.IsSuccessful)
        {
            return new ApiResponse
            {
                IsSuccess = true,
                Content = response.Content,
                HttpStatusCode = ToNullableHttpStatusCode(response.StatusCode),
                ErrorKind = ApiErrorKind.None,
                IsRateLimitWarning = IsNearRateLimit(response)
            };
        }

        if (response.ResponseStatus == ResponseStatus.TimedOut || response.ErrorException is TimeoutException or TimeoutRejectedException)
        {
            _logger.LogRequestTimedOut(response.Request.Resource);

            return new ApiResponse
            {
                IsSuccess = false,
                HttpStatusCode = ToNullableHttpStatusCode(response.StatusCode),
                ErrorKind = ApiErrorKind.Timeout,
                ErrorMessage = RequestTimeoutErrorMessage
            };
        }

        if (response.ErrorException is BrokenCircuitException)
        {
            _logger.LogApiErrorResponse(response.StatusCode, response.ErrorMessage);

            return new ApiResponse
            {
                IsSuccess = false,
                HttpStatusCode = null,
                ErrorKind = ApiErrorKind.ConnectionFailed,
                ErrorMessage = RequestExecutionErrorMessage
            };
        }

        HttpStatusCode? httpStatusCode = ToNullableHttpStatusCode(response.StatusCode);

        ApiErrorKind errorKind = httpStatusCode switch
        {
            null => ApiErrorKind.ConnectionFailed,
            HttpStatusCode.TooManyRequests => ApiErrorKind.RateLimited,
            HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => ApiErrorKind.Timeout,
            _ => ApiErrorKind.HttpError
        };

        _logger.LogApiErrorResponse(response.StatusCode, response.ErrorMessage);

        return new ApiResponse
        {
            IsSuccess = false,
            HttpStatusCode = httpStatusCode,
            ErrorKind = errorKind,
            ErrorMessage = response.ErrorMessage ?? response.StatusDescription
        };
    }

    private static TokenBucketRateLimiter CreateDefaultRateLimiter()
    {
        TokenBucketRateLimiterOptions options = new()
        {
            TokenLimit = 30,
            TokensPerPeriod = 30,
            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
            QueueLimit = 100,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true
        };

        return new TokenBucketRateLimiter(options);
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
}

