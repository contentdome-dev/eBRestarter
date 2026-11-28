namespace eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.Enums;

/// <summary>
/// Reason that accompanies a cycle state. The UI turns it into a localized text.
/// </summary>
public enum CycleNotice
{
    None,

    /// <summary>The settings are incomplete (for example no eBesucher username).</summary>
    InvalidSettings,

    /// <summary>The browser could not be started; a new attempt follows after a cooldown.</summary>
    BrowserStartFailed,

    /// <summary>The browser was closed outside of eBRestarter; it is restarted after a cooldown.</summary>
    BrowserClosedUnexpectedly,

    /// <summary>The scheduled cleanup failed; the cycle continues.</summary>
    CleanupFailed,

    /// <summary>The cycle stopped because of an unexpected error (details in the log).</summary>
    Faulted,
}
