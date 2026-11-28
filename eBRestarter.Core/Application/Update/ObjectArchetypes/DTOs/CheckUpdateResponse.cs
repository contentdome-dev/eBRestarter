namespace eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;

public sealed record CheckUpdateResponse(bool IsUpdateAvailable, string LatestVersion);

