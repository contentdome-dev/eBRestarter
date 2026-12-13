namespace eBRestarter.Application.Update.ObjectArchetypes.DTOs;

/// <summary>
/// Result of checking whether a newer application version is available.
/// </summary>
/// <param name="CheckFailed">See <see cref="UpdateInfo.CheckFailed"/>.</param>
public sealed record CheckUpdateResponse(bool IsUpdateAvailable, string LatestVersion, bool CheckFailed);
