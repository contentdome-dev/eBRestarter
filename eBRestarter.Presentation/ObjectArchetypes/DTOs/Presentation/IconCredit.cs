namespace eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

public sealed record IconCredit
{
    public string IconCreator { get; set; } = string.Empty;

    public string IconImageSource { get; init; } = string.Empty;

    public string IconHyperLink { get; init; } = string.Empty;

    public string IconHyperLinkContent { get; init; } = string.Empty;
}
