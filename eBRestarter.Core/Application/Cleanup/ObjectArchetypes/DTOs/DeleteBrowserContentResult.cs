using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;

#pragma warning disable S2094

public sealed record DeleteBrowserContentSuccess;

/// <summary>
/// The eBRestarter browser instance is still running, so its profile cannot be cleaned.
/// </summary>
public sealed record DeleteBrowserContentProcessConflict;

public sealed record DeleteBrowserContentFailure(CleanupFailureReason Reason);

public union DeleteBrowserContentResult(
    DeleteBrowserContentSuccess,
    DeleteBrowserContentProcessConflict,
    DeleteBrowserContentFailure);
