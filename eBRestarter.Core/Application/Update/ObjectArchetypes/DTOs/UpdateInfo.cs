namespace eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;

public sealed record UpdateInfo
{
    /// <summary>
    /// The check could not reach GitHub or could not read its answer, so it says nothing about a newer version.
    /// A repository without any release is no failure: then no update is available.
    /// </summary>
    public bool CheckFailed { get; init; }

    public bool IsUpdateAvailable { get; init; }

    public string LatestVersion { get; init; } = string.Empty;

    public string CurrentVersion { get; init; } = string.Empty;

    public string DownloadUrl { get; init; } = string.Empty;

    public string Changelog { get; init; } = string.Empty;

    public DateTime PublishedAt { get; init; }
}
