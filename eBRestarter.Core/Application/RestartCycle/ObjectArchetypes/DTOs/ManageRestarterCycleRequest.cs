using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;

public sealed record ManageRestarterCycleRequest(
    BrowserType BrowserType,
    string Username,
    int RuntimeSeconds,
    int PauseSeconds,
    bool CheckBrowserAliveRoutine
);


