namespace eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;

/// <param name="CheckFailed">See <see cref="UpdateInfo.CheckFailed"/>.</param>
public sealed record CheckUpdateResponse(bool IsUpdateAvailable, string LatestVersion, bool CheckFailed);
