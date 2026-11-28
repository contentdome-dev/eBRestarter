using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.ObjectArchetypes.DTOs;

public sealed record ExtensionConfig
{
    public string LANGUAGE { get; init; } = "DE";

    public string ZIEL_URL { get; init; } = EVisitorLinks.SurfbarBaseUrl;

    public int WARTEZEIT_MS { get; init; } = 180000;
}
