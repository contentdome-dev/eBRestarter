namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

/// <summary>
/// Runs WMI queries. Only this wrapper calls WMI; building the query and interpreting the results stays with the caller.
/// </summary>
public interface IWmiQueryWrapper
{
    /// <summary>
    /// Runs the WQL <paramref name="query"/> and returns, for every result object, the values of
    /// <paramref name="propertyNames"/> by property name. WMI failures surface as
    /// <see cref="System.Management.ManagementException"/>, <see cref="System.Runtime.InteropServices.COMException"/>
    /// or <see cref="UnauthorizedAccessException"/>.
    /// </summary>
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Query(string query, IReadOnlyList<string> propertyNames);
}
