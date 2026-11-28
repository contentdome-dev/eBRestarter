using eBRestarter.Core.Application.Settings.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.Settings.Ports.Inbound;

public interface IInboundPortStartupConfigProvider
{
    StartupDisplayPreferences RetrieveStartupPreferences();
}

