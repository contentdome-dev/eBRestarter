using eBRestarter.Application.Settings.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.Settings.Ports.Inbound;

public interface IInboundPortStartupConfigProvider
{
    StartupDisplayPreferences RetrieveStartupPreferences();
}

