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
        NavigationRouteProvider sut = new();
        sut.RegisterRoute("Overview", typeof(OverviewPage));
        sut.RegisterRoute("Options", typeof(OptionsPage));
        return sut;
    }

    [Fact]
    public void TryResolveTarget_ShouldReturnTheRegisteredPage_WhenNoPageIsShown()
    {
        NavigationRouteProvider sut = CreateWithRoutes();

        sut.TryResolveTarget("Options", null, out Type? pageType).ShouldBeTrue();

        pageType.ShouldBe(typeof(OptionsPage));
    }

    [Fact]
    public void TryResolveTarget_ShouldReturnTheRegisteredPage_WhenAnotherPageIsShown()
    {
        NavigationRouteProvider sut = CreateWithRoutes();

        sut.TryResolveTarget("Options", typeof(OverviewPage), out Type? pageType).ShouldBeTrue();

        pageType.ShouldBe(typeof(OptionsPage));
    }

    [Fact]
    public void TryResolveTarget_ShouldRefuse_WhenThePageIsAlreadyShown()
    {
        NavigationRouteProvider sut = CreateWithRoutes();

        sut.TryResolveTarget("Options", typeof(OptionsPage), out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("Settings")]
    [InlineData("options")]
    public void TryResolveTarget_ShouldRefuse_WhenTheKeyIsNotRegistered(string key)
    {
        NavigationRouteProvider sut = CreateWithRoutes();

        sut.TryResolveTarget(key, null, out Type? pageType).ShouldBeFalse();

        pageType.ShouldBeNull();
    }

    [Fact]
    public void RegisterRoute_ShouldKeepTheFirstPage_WhenAKeyIsRegisteredTwice()
    {
        NavigationRouteProvider sut = CreateWithRoutes();

        sut.RegisterRoute("Options", typeof(OverviewPage));

        sut.TryResolveTarget("Options", null, out Type? pageType).ShouldBeTrue();
        pageType.ShouldBe(typeof(OptionsPage));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void RegisterRoute_ShouldRejectABlankKey(string? key)
    {
        NavigationRouteProvider sut = new();

        Should.Throw<ArgumentException>(() => sut.RegisterRoute(key!, typeof(OptionsPage)));
    }

    [Fact]
    public void RegisterRoute_ShouldRejectAMissingPage()
    {
        NavigationRouteProvider sut = new();

        Should.Throw<ArgumentNullException>(() => sut.RegisterRoute("Options", null!));
    }

    [Fact]
    public void FindKey_ShouldReturnTheKeyOfARegisteredPage()
    {
        NavigationRouteProvider sut = new();
        sut.RegisterRoute("Overview", typeof(OverviewPage));
        sut.RegisterRoute("Options", typeof(OptionsPage));

        sut.FindKey(typeof(OptionsPage)).ShouldBe("Options");
        sut.FindKey(typeof(OverviewPage)).ShouldBe("Overview");
    }

    [Fact]
    public void FindKey_ShouldReturnNothing_ForAPageWithoutRoute()
    {
        NavigationRouteProvider sut = new();
        sut.RegisterRoute("Overview", typeof(OverviewPage));

        sut.FindKey(typeof(OptionsPage)).ShouldBeNull();
    }

    [Fact]
    public void FindKey_ShouldRejectAMissingPage()
    {
        Should.Throw<ArgumentNullException>(() => new NavigationRouteProvider().FindKey(null!));
    }
}
