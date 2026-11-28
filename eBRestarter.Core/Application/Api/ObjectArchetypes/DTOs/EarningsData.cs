namespace eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;

public sealed record EarningsData(
    double[] HourlyEarnings,
    double[] DailyEarnings,
    double[] MonthlyEarnings,
    double YearlySum,
    double MonthlySum,
    double TodaySum
);