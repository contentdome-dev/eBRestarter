using Microsoft.Extensions.Time.Testing;
using Shouldly;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Constants;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Api;

[Trait("Category", "Mutation")]
public sealed class ApiWebLinksMutationTests
{
    [Fact]
    public void GetHourlyEarnings_ShouldAskForTheLocalDateOfTheGivenClock()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 3, 7, 23, 30, 0, TimeSpan.Zero));
        timeProvider.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test+05", TimeSpan.FromHours(5), "Test+05", "Test+05"));

        string url = ApiWebLinks.GetHourlyEarnings(timeProvider);

        url.ShouldBe("https://www.ebesucher.de/api/visitor_exchange.json/account/earnings_hourly/2026-03-08?timezone=Europe%2FBerlin");
    }
}
