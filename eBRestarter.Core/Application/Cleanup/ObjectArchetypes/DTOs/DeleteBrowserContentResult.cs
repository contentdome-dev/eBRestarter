using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;

#pragma warning disable S2094

/// <param name="ItemsNotDeleted">Files and folders that stayed, for example because another program used them.</param>
public sealed record DeleteBrowserContentSuccess(int ItemsNotDeleted = 0);

/// <summary>
/// The eBRestarter browser instance is still running, so its profile cannot be cleaned.
/// </summary>
public sealed record DeleteBrowserContentProcessConflict;

public sealed record DeleteBrowserContentFailure(CleanupFailureReason Reason);

public union DeleteBrowserContentResult(
    DeleteBrowserContentSuccess,
    DeleteBrowserContentProcessConflict,
    DeleteBrowserContentFailure);
