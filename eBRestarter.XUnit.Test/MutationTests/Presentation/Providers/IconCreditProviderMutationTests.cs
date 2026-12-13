using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Providers;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Providers;

[Trait("Category", "Mutation")]
public sealed class IconCreditProviderMutationTests
{
    private const string FontAwesome = "Font Awesome Free by Fonticons, Inc., CC BY 4.0";
    private const string IconFolder = "/Resources/Visuals/Icons/Intersection/";

    [Fact]
    public void GetIconCredits_ShouldCreditEveryBrowserIconWithItsSourceAndLink()
    {
        List<IconCredit> credits = new IconCreditProvider().GetIconCredits();

        credits.ShouldBe(new[]
        {
            Credit("Brave: " + FontAwesome, "fa_brave.png", "https://fontawesome.com/icons/brave"),
            Credit("Chrome: " + FontAwesome, "fa_chrome.png", "https://fontawesome.com/icons/chrome"),
            Credit("Edge: " + FontAwesome, "fa_edge.png", "https://fontawesome.com/icons/edge"),
            Credit("Firefox: " + FontAwesome, "fa_firefox.png", "https://fontawesome.com/icons/firefox"),
            Credit("Vivaldi: Vivaldi Technologies, CC BY 4.0 (vector file: Simple Icons)", "si_vivaldi.png", "https://vivaldi.com/press/"),
        });
    }

    private static IconCredit Credit(string creator, string fileName, string url)
    {
        return new()
        {
            IconCreator = creator,
            IconImageSource = IconFolder + fileName,
            IconHyperLink = url,
            IconHyperLinkContent = url,
        };
    }
}
