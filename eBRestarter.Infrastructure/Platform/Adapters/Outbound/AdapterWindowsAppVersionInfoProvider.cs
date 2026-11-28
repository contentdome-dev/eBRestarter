using System.Reflection;
using eBRestarter.Core.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsAppVersionInfoProvider : IOutboundPortAppVersionInfoProvider
{
    private static readonly string FallbackVersion = new Version(1, 0, 0, 0).ToString();

    public string RetrieveAppVersion() =>
        Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? FallbackVersion;
}
