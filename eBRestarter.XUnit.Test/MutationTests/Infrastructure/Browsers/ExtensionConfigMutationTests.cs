using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

[Trait("Category", "Mutation")]
public sealed class ExtensionConfigMutationTests
{
    [Fact]
    public void Constructor_ShouldDefaultToGermanTheSurfbarAndThreeMinutes()
    {
        ExtensionConfig config = new();

        config.LANGUAGE.ShouldBe("DE");
        config.ZIEL_URL.ShouldBe(EVisitorLinks.SurfbarBaseUrl);
        config.WARTEZEIT_MS.ShouldBe(180000);
    }
}
