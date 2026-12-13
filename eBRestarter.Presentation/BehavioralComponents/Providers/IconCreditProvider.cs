using System.Collections.Generic;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

namespace eBRestarter.Presentation.BehavioralComponents.Providers;

public sealed class IconCreditProvider : IIconCreditProvider
{
    private const string FontAwesomeCredit = "Font Awesome Free by Fonticons, Inc., CC BY 4.0";
    private const string FontAwesomeUrl = "https://fontawesome.com/icons/";
    private const string IconPath = "/Resources/Visuals/Icons/Intersection/";
    private const string VivaldiCredit = "Vivaldi Technologies, CC BY 4.0 (vector file: Simple Icons)";
    private const string VivaldiUrl = "https://vivaldi.com/press/";

    private static readonly List<IconCredit> StaticIconCredits = BuildIconCredits();

    public List<IconCredit> GetIconCredits()
    {
        return StaticIconCredits;
    }

    private static List<IconCredit> BuildIconCredits()
    {
        static IconCredit CreateCredit(string browser, string creator, string fileName, string url)
        {
            return new()
            {
                IconCreator = $"{browser}: {creator}",
                IconImageSource = IconPath + fileName,
                IconHyperLink = url,
                IconHyperLinkContent = url
            };
        }

        return
        [
            CreateCredit("Brave", FontAwesomeCredit, "fa_brave.png", FontAwesomeUrl + "brave"),
            CreateCredit("Chrome", FontAwesomeCredit, "fa_chrome.png", FontAwesomeUrl + "chrome"),
            CreateCredit("Edge", FontAwesomeCredit, "fa_edge.png", FontAwesomeUrl + "edge"),
            CreateCredit("Firefox", FontAwesomeCredit, "fa_firefox.png", FontAwesomeUrl + "firefox"),
            CreateCredit("Vivaldi", VivaldiCredit, "si_vivaldi.png", VivaldiUrl)
        ];
    }
}
