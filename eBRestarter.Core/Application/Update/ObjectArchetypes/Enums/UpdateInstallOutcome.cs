namespace eBRestarter.Core.Application.Update.ObjectArchetypes.Enums;

/// <summary>How an attempt to install the latest release ended.</summary>
public enum UpdateInstallOutcome
{
    /// <summary>Setup finished successfully; the app exits.</summary>
    Installed,

    /// <summary>GitHub offers no newer version (any more).</summary>
    NoUpdateAvailable,

    /// <summary>The check before the download failed; see <see cref="DTOs.UpdateInfo.CheckFailed"/>.</summary>
    CheckFailed,

    /// <summary>
    /// The download was refused: the release has no setup file, its address is not an approved GitHub host, or the
    /// file has no valid signature (then it is deleted).
    /// </summary>
    DownloadRejected,

    /// <summary>Setup did not start, was cancelled or failed; the app stays open.</summary>
    InstallerNotCompleted,
}
