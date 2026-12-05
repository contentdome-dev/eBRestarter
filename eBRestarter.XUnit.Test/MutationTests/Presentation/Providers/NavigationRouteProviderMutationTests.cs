using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Providers;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Providers;

[Trait("Category", "Mutation")]
public sealed class NavigationRouteProviderMutationTests
{
    private sealed class OverviewPage;

    private sealed class OptionsPage;

    private static NavigationRouteProvider CreateWithRoutes()
    {
        var sut = new NavigationRouteProvider();
        sut.RegisterRoute("Overview", typeof(OverviewPage));
        sut.RegisterRoute("Options", typeof(OptionsPage));
        return sut;
    }

    [Fact]
    public void TryResolveTarget_ShouldReturnTheRegisteredPage_WhenNoPageIsShown()
    {
        var sut = CreateWithRoutes();

        sut.TryResolveTarget("Options", null, out var pageType).ShouldBeTrue();

        pageType.ShouldBe(typeof(OptionsPage));
    }

    [Fact]
    public void TryResolveTarget_ShouldReturnTheRegisteredPage_WhenAnotherPageIsShown()
    {
        var sut = CreateWithRoutes();

        sut.TryResolveTarget("Options", typeof(OverviewPage), out var pageType).ShouldBeTrue();

        pageType.ShouldBe(typeof(OptionsPage));
    }

    [Fact]
    public void TryResolveTarget_ShouldRefuse_WhenThePageIsAlreadyShown()
    {
        var sut = CreateWithRoutes();

        sut.TryResolveTarget("Options", typeof(OptionsPage), out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("Settings")]
    [InlineData("options")]
    public void TryResolveTarget_ShouldRefuse_WhenTheKeyIsNotRegistered(string key)
    {
        var sut = CreateWithRoutes();

        sut.TryResolveTarget(key, null, out var pageType).ShouldBeFalse();

        pageType.ShouldBeNull();
    }

    [Fact]
    public void RegisterRoute_ShouldKeepTheFirstPage_WhenAKeyIsRegisteredTwice()
    {
        var sut = CreateWithRoutes();

        sut.RegisterRoute("Options", typeof(OverviewPage));

        sut.TryResolveTarget("Options", null, out var pageType).ShouldBeTrue();
        pageType.ShouldBe(typeof(OptionsPage));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void RegisterRoute_ShouldRejectABlankKey(string? key)
    {
        var sut = new NavigationRouteProvider();

        Should.Throw<ArgumentException>(() => sut.RegisterRoute(key!, typeof(OptionsPage)));
    }

    [Fact]
    public void RegisterRoute_ShouldRejectAMissingPage()
    {
        var sut = new NavigationRouteProvider();

        Should.Throw<ArgumentNullException>(() => sut.RegisterRoute("Options", null!));
    }

    [Fact]
    public void FindKey_ShouldReturnTheKeyOfARegisteredPage()
    {
        var sut = new NavigationRouteProvider();
        sut.RegisterRoute("Overview", typeof(OverviewPage));
        sut.RegisterRoute("Options", typeof(OptionsPage));

        sut.FindKey(typeof(OptionsPage)).ShouldBe("Options");
        sut.FindKey(typeof(OverviewPage)).ShouldBe("Overview");
    }

    [Fact]
    public void FindKey_ShouldReturnNothing_ForAPageWithoutRoute()
    {
        var sut = new NavigationRouteProvider();
        sut.RegisterRoute("Overview", typeof(OverviewPage));

        sut.FindKey(typeof(OptionsPage)).ShouldBeNull();
    }

    [Fact]
    public void FindKey_ShouldRejectAMissingPage()
    {
        Should.Throw<ArgumentNullException>(() => new NavigationRouteProvider().FindKey(null!));
    }
}
