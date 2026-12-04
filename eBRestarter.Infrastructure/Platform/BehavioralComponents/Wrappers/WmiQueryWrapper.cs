using System.Management;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

[SupportedOSPlatform("windows")]
public sealed class WmiQueryWrapper : IWmiQueryWrapper
{
    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Query(string query, IReadOnlyList<string> propertyNames)
    {
        using var searcher = new ManagementObjectSearcher(query);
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
