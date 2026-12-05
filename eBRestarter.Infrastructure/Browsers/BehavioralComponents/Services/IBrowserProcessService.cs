namespace eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;

/// <summary>
/// Finds and closes the browser processes that run with a specific profile directory.
/// </summary>
public interface IBrowserProcessService
{
    /// <summary>
    /// Ids of the running <paramref name="executableName"/> processes whose command line contains
    /// <paramref name="profileDirectory"/>.
    /// </summary>
    /// <returns>
    /// <see langword="null"/> if Windows could not list the command lines (WMI failed): then it is unknown whether the
    /// browser runs.
    /// </returns>
    IReadOnlyList<int>? FindProfileProcesses(string executableName, string profileDirectory);

    /// <summary>
    /// Asks the processes to close their main window and terminates the process trees that are still
    /// running after <paramref name="gracePeriod"/>.
    /// </summary>
    Task CloseAsync(IReadOnlyList<int> processIds, TimeSpan gracePeriod, CancellationToken cancellationToken);
}
