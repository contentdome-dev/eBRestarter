namespace eBRestarter.Application.Common.ObjectArchetypes.Constants;

public static class EVisitorLinks
{
    /// <summary>The surfbar URL; the eBesucher username is appended.</summary>
    public const string SurfbarBaseUrl = "https://www.ebesucher.de/surfbar/";

    public static string SurfbarFor(string username)
    {
        return SurfbarBaseUrl + Uri.EscapeDataString(username);
    }
}
