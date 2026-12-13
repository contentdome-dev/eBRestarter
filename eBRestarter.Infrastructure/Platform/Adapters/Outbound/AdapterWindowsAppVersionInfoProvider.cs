using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsAppVersionInfoProvider : IOutboundPortAppVersionInfoProvider
{
    private static readonly string FallbackVersion = new Version(1, 0, 0, 0).ToString();

    private readonly Func<Assembly?> _entryAssemblySource;


    [ActivatorUtilitiesConstructor]
    public AdapterWindowsAppVersionInfoProvider()
        : this(Assembly.GetEntryAssembly)
    {
    }

    /// <summary>
    /// Initializes the provider with a custom entry-assembly lookup delegate.
    /// </summary>
    /// <param name="entryAssemblySource">
    /// Returns the assembly whose version is the version of the app; asked on every call. <see langword="null"/>
    /// (no entry assembly, for example in an unmanaged host) falls back to 1.0.0.0.
    /// </param>
    public AdapterWindowsAppVersionInfoProvider(Func<Assembly?> entryAssemblySource)
    {
        _entryAssemblySource = entryAssemblySource;
    }


    public string RetrieveAppVersion()
    {
        Version? version = _entryAssemblySource()?.GetName().Version;
        if (version is null)
        {
            return FallbackVersion;
        }

        return version.ToString();
    }
}
