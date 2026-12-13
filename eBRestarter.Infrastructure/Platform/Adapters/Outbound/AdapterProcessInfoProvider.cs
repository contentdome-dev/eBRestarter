using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterProcessInfoProvider : IOutboundPortProcessInfoProvider
{
    public string GetCurrentExecutablePath()
    {
        return Environment.ProcessPath!;
    }
}
