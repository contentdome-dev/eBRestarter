using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Utilities;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Constants;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Api;

[Trait("Category", "Mutation")]
public sealed class ApiWebLinksMutationTests
{
    [Fact]
    public void HourlyEarningsOf_ShouldAskForTheGivenDayInBerlinTime()
    {
        string url = ApiWebLinks.HourlyEarningsOf(new DateOnly(2026, 3, 8));

        url.ShouldBe("https://www.ebesucher.de/api/visitor_exchange.json/account/earnings_hourly/2026-03-08?timezone=Europe%2FBerlin");
    }

    [Fact]
    public void Now_ShouldGiveTheTimeInBerlin_WhateverTheTimeZoneOfThisPc()
    {
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 3, 7, 23, 30, 0, TimeSpan.Zero));
        timeProvider.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test-08", TimeSpan.FromHours(-8), "Test-08", "Test-08"));

        DateTimeOffset now = EVisitorApiClockUtility.Now(timeProvider);

        now.ShouldBe(new DateTimeOffset(2026, 3, 8, 0, 30, 0, TimeSpan.FromHours(1)));
        now.Offset.ShouldBe(TimeSpan.FromHours(1));
    }

    [Fact]
    public void Now_ShouldUseSummerTime_InSummer()
    {
        DateTimeOffset now = EVisitorApiClockUtility.Now(new FakeTimeProvider(new DateTimeOffset(2026, 7, 15, 22, 30, 0, TimeSpan.Zero)));

        now.Offset.ShouldBe(TimeSpan.FromHours(2));
        now.Day.ShouldBe(16);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(7, 2)]
    public void StartOfDay_ShouldBeMidnightInBerlin_WithTheOffsetOfThatDay(int month, int expectedOffsetHours)
    {
        DateTimeOffset start = EVisitorApiClockUtility.StartOfDay(2026, month, 1);

        start.ShouldBe(new DateTimeOffset(2026, month, 1, 0, 0, 0, TimeSpan.FromHours(expectedOffsetHours)));
        start.Offset.ShouldBe(TimeSpan.FromHours(expectedOffsetHours));
    }

    [Fact]
    public void Now_ShouldRejectAMissingClock()
    {
        Should.Throw<ArgumentNullException>(() => EVisitorApiClockUtility.Now(null!));
    }
}
