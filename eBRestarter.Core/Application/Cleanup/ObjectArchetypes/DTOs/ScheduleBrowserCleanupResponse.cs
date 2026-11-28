namespace eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;

public sealed record ScheduleBrowserCleanupResponse(bool IsActive, DateTime? NextDate);

