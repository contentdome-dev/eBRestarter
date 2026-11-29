namespace eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;

/// <summary>
/// Settings of the restarter task as shown in the UI (data only; the UI formats the texts).
/// </summary>
public sealed record RestartTaskDisplayState
{
    public string Username { get; init; } = string.Empty;

    /// <summary>Selected browser as stored in the settings; empty when none was chosen yet.</summary>
    public string SelectedBrowser { get; init; } = string.Empty;

    public int RuntimeSeconds { get; init; }

    public int PauseSeconds { get; init; }

    public bool CheckBrowserAliveRoutine { get; init; }

    public bool IsCleanupActive { get; init; }

    /// <summary>Date of the next scheduled cleanup; <see langword="null"/> when the cleanup is disabled.</summary>
    public DateTime? NextCleanupDate { get; init; }

    /// <summary>The next cleanup is due and runs as soon as the restarter cycle is running.</summary>
    public bool IsCleanupDue { get; init; }
}
