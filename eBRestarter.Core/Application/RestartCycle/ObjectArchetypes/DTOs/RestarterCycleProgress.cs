using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;

/// <summary>
/// State of the restarter cycle. Contains no texts; the UI formats them from state, notice and counters.
/// </summary>
public readonly record struct RestarterCycleProgress(
    RestartTaskState State,
    int SecondsRemaining,
    CycleNotice Notice = CycleNotice.None,
    int CleanupCompletedSteps = 0,
    int CleanupTotalSteps = 0);
