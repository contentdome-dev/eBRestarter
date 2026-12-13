using eBRestarter.Application.Cleanup.ObjectArchetypes.Enums;

namespace eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;

/// <summary>
/// Browser content cleanup completed.
/// </summary>
/// <param name="ItemsNotDeleted">Files and folders that stayed, for example because another program used them.</param>
public sealed record DeleteBrowserContentSuccess(int ItemsNotDeleted = 0);

/// <summary>
/// The eBRestarter browser instance is still running, so its profile cannot be cleaned.
/// </summary>
public readonly record struct DeleteBrowserContentProcessConflict;

public sealed record DeleteBrowserContentFailure(CleanupFailureReason Reason);

public readonly union DeleteBrowserContentResult(
    DeleteBrowserContentSuccess,
    DeleteBrowserContentProcessConflict,
    DeleteBrowserContentFailure);

