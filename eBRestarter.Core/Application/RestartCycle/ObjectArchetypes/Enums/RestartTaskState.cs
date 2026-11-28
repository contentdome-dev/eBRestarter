namespace eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;

public enum RestartTaskState
{
    Idle,
    InitialDelay,
    Running,
    Cooldown,
    Cleaning,
}
