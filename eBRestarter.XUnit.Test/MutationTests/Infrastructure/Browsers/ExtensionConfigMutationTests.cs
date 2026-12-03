using Shouldly;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

[Trait("Category", "Mutation")]
public sealed class ExtensionConfigMutationTests
{
    [Fact]
    public void Constructor_ShouldDefaultToGermanTheSurfbarAndThreeMinutes()
    {
        var config = new ExtensionConfig();

        config.LANGUAGE.ShouldBe("DE");
        config.ZIEL_URL.ShouldBe(EVisitorLinks.SurfbarBaseUrl);
        config.WARTEZEIT_MS.ShouldBe(180000);
    }
}
