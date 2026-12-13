namespace eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;

/// <summary>
/// Result of toggling Microsoft Edge Startup Boost.
/// </summary>
/// <param name="Success">Whether the setting was changed.</param>
/// <param name="NewState">The effective state after the call (the previous state if the change failed).</param>
public sealed record ToggleEdgeStartupBoostResponse(bool Success, bool NewState);
