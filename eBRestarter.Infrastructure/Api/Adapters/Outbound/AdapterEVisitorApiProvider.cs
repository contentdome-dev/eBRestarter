using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Application.Api.Ports.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Extensions;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Utilities;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Infrastructure.Api.Adapters.Outbound;

public sealed class AdapterEVisitorApiProvider : IOutboundPortEVisitorApiProvider
{
    private const int HoursInDayCount = 24;
    private const int MonthsInYearCount = 12;

    private readonly ILogger<AdapterEVisitorApiProvider> _logger;
    private readonly IRestClient _restClientPort;
    private readonly TimeProvider _timeProvider;

    public AdapterEVisitorApiProvider(
        ILogger<AdapterEVisitorApiProvider> logger,
        IRestClient restClientPort,
        TimeProvider? timeProvider = null)
    {
        _logger = logger;
        _restClientPort = restClientPort;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }


    public async Task<EarningsData?> RetrieveEarningsAsync(ApiCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        string username = credentials.Username;
        string apiKey = credentials.ApiKey;

        DateTimeOffset now = EVisitorApiClockUtility.Now(_timeProvider);

        DateTimeOffset startOfMonth = EVisitorApiClockUtility.StartOfDay(now.Year, now.Month, 1);

        DateTimeOffset startOfYear = EVisitorApiClockUtility.StartOfDay(now.Year, 1, 1);

        try
        {
            Task<double[]> tHourly = RetrieveHourlyEarningsRawAsync(username, apiKey);

            Task<double[]> tMonthlyDetails = RetrieveDailyEarningsRawAsync(username, apiKey, startOfMonth, now);

            Task<double[]> tYearlyDetails = RetrieveMonthlyEarningsRawAsync(username, apiKey, startOfYear, now);

            await Task.WhenAll(tHourly, tMonthlyDetails, tYearlyDetails).ConfigureAwait(false);

            double[] hourlyArray = await tHourly.ConfigureAwait(false);
            double[] dailyArray = await tMonthlyDetails.ConfigureAwait(false);
            double[] monthlyArray = await tYearlyDetails.ConfigureAwait(false);

            double monthlySum = dailyArray.Sum();
            double yearlySum = monthlyArray.Sum();
            double todaySum = hourlyArray.Sum();

            return new EarningsData(hourlyArray, dailyArray, monthlyArray, yearlySum, monthlySum, todaySum);
        }
        catch (Exception exception)
        {
            _logger.LogEarningsRetrievalFailed(exception);

            return null;
        }
    }

    public async Task<IpInfoData?> RetrieveIpInfoAsync()
    {
        ApiRequest request = new()
        {
            Url = ApiWebLinks.IpLink
        };

        ApiResponse response = await _restClientPort.ExecuteGetAsync(request).ConfigureAwait(false);

        if (response.IsSuccess is false || string.IsNullOrEmpty(response.Content))
        {
            return null;
        }

        try
        {
            return EVisitorApiResponseUtility.ParseIpInfo(response.Content, _logger);
        }
        catch (Exception exception)
        {
            _logger.LogResponseParsingFailed(exception, "IP data");

            return null;
        }
    }

    private async Task<double[]> RetrieveDailyEarningsRawAsync(
        string username,
        string apiKey,
        DateTimeOffset start,
        DateTimeOffset end)
    {
        long unixStart = start.ToUnixTimeSeconds();
        long unixEnd = end.ToUnixTimeSeconds();

        string url = $"{ApiWebLinks.EarningsThisMonth}{unixStart}-{unixEnd}";

        ApiRequest request = new()
        {
            Url = url,
            Username = username,
            Password = apiKey
        };

        int daysInMonth = DateTime.DaysInMonth(start.Year, start.Month);

        ApiResponse response = await _restClientPort.ExecuteGetAsync(request).ConfigureAwait(false);

        EnsureSucceeded(response, "daily earnings");

        try
        {
            return EVisitorApiResponseUtility.ParseDailyEarnings(response.Content, start.Year, start.Month, _logger);
        }
        catch (Exception exception)
        {
            _logger.LogResponseParsingFailed(exception, "daily earnings");
            return new double[daysInMonth];
        }
    }

    private async Task<double[]> RetrieveHourlyEarningsRawAsync(string username, string apiKey)
    {
        ApiRequest request = new()
        {
            Url = ApiWebLinks.HourlyEarningsOf(DateOnly.FromDateTime(EVisitorApiClockUtility.Now(_timeProvider).DateTime)),
            Username = username,
            Password = apiKey
        };

        ApiResponse response = await _restClientPort.ExecuteGetAsync(request).ConfigureAwait(false);

        EnsureSucceeded(response, "hourly earnings");

        try
        {
            return EVisitorApiResponseUtility.ParseHourlyEarnings(response.Content, _logger);
        }
        catch (Exception exception)
        {
            _logger.LogResponseParsingFailed(exception, "hourly earnings");

            return new double[HoursInDayCount];
        }
    }

    private async Task<double[]> RetrieveMonthlyEarningsRawAsync(
        string username,
        string apiKey,
        DateTimeOffset start,
        DateTimeOffset end)
    {
        long unixStart = start.ToUnixTimeSeconds();
        long unixEnd = end.ToUnixTimeSeconds();

        string url = $"{ApiWebLinks.EarningsThisMonth}{unixStart}-{unixEnd}";

        ApiRequest request = new()
        {
            Url = url,
            Username = username,
            Password = apiKey
        };

        ApiResponse response = await _restClientPort.ExecuteGetAsync(request).ConfigureAwait(false);

        EnsureSucceeded(response, "monthly earnings");

        try
        {
            return EVisitorApiResponseUtility.ParseMonthlyEarnings(response.Content, start.Year, _logger);
        }
        catch (Exception exception)
        {
            _logger.LogResponseParsingFailed(exception, "monthly earnings");

            return new double[MonthsInYearCount];
        }
    }


    // A failed request must not look like a period without points: the whole retrieval fails, and the overview keeps
    // the last values and says that the retrieval failed.
    private static void EnsureSucceeded(ApiResponse response, string dataType)
    {
        if (response.IsSuccess is false)
        {
            throw new HttpRequestException($"The request for the {dataType} failed.");
        }
    }
}
