using System.Management;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

[SupportedOSPlatform("windows")]
public sealed class WmiQueryWrapper : IWmiQueryWrapper
{
    // Without a limit a hung WMI service would block the caller, and with it stopping the surf cycle, for good.
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The options of every query: limited in time, and read once from start to end.</summary>
    public static System.Management.EnumerationOptions CreateQueryOptions() =>
        new() { Timeout = QueryTimeout, ReturnImmediately = true, Rewindable = false };

    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Query(string query, IReadOnlyList<string> propertyNames)
    {
        using var searcher = new ManagementObjectSearcher(new ManagementScope(), new ObjectQuery(query), CreateQueryOptions());
        using var results = searcher.Get();

        List<IReadOnlyDictionary<string, object?>> rows = [];
        foreach (ManagementBaseObject result in results)
        {
            using (result)
            {
                rows.Add(propertyNames.ToDictionary(name => name, name => (object?)result[name], StringComparer.Ordinal));
            }
        }

        return rows;
    }
}
