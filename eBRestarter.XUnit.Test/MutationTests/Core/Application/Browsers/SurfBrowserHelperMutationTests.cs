using Shouldly;
using eBRestarter.Application.Browsers.BehavioralComponents.Helpers;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Browsers;

[Trait("Category", "Mutation")]
public sealed class SurfBrowserHelperMutationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryResolve_ShouldUseEdge_AsLongAsNoBrowserIsChosen(string? selected)
    {
        SurfBrowserHelper.TryResolve(selected, out BrowserType browserType).ShouldBeTrue();

        browserType.ShouldBe(BrowserType.Edge);
        SurfBrowserHelper.DefaultBrowser.ShouldBe(BrowserType.Edge);
    }

    [Theory]
    [InlineData("Brave", BrowserType.Brave)]
    [InlineData("chrome", BrowserType.Chrome)]
    [InlineData(" Firefox ", BrowserType.Firefox)]
    [InlineData("VIVALDI", BrowserType.Vivaldi)]
    [InlineData("Edge", BrowserType.Edge)]
    public void TryResolve_ShouldUseTheChosenBrowser(string selected, BrowserType expected)
    {
        SurfBrowserHelper.TryResolve(selected, out BrowserType browserType).ShouldBeTrue();

        browserType.ShouldBe(expected);
    }

    [Theory]
    [InlineData("Netscape")]
    [InlineData("1")]
    [InlineData("Brave, Chrome")]
    [InlineData("-1")]
    public void TryResolve_ShouldRejectAnUnknownBrowser(string selected)
    {
        SurfBrowserHelper.TryResolve(selected, out BrowserType browserType).ShouldBeFalse();

        browserType.ShouldBe(SurfBrowserHelper.DefaultBrowser);
    }
}
