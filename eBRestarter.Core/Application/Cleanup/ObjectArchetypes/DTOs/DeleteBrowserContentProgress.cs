using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;

/// <summary>
/// Progress of a browser cleanup. The UI turns <see cref="Stage"/> into a localized text.
/// </summary>
public readonly record struct DeleteBrowserContentProgress(CleanupStage Stage, int CompletedSteps, int TotalSteps);
