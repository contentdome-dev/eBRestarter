using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Extensions;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

/// <summary>
/// Base class for the supported browsers. eBRestarter runs every browser in a dedicated profile below
/// <see cref="IOutboundPortOsAppPathProvider.RetrieveBrowserProfilesPath"/>; closing, the running check and the cache
/// cleanup only ever affect that profile.
/// </summary>
public abstract partial class AdapterBrowserBaseWrapper : IOutboundPortBrowser
{
    private const string CurrentVersionValueName = "CurrentVersion";
    private const string DefaultVersion = "Unknown";
    private const string ExecutableExtension = ".exe";
    private const string InstallLocationValueName = "InstallLocation";
    private const string VersionValueName = "version";

    private static readonly TimeSpan CloseGracePeriod = TimeSpan.FromSeconds(5);

    protected readonly IOutboundPortFileSystem _fileSystemPort;
    protected readonly ILogger _logger;
    protected readonly IOutboundPortOsProcessControl _processControlPort;
    protected readonly IOutboundPortSystemConfigurationRepository _settingsPort;

    private readonly IBrowserProcessService _processService;
    private readonly IOutboundPortOsAppPathProvider _storagePaths;

    protected AdapterBrowserBaseWrapper(
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortSystemConfigurationRepository settingsPort,
        IOutboundPortFileSystem fileSystemPort,
        IBrowserProcessService processService,
        IOutboundPortOsAppPathProvider storagePaths,
        ILogger logger,
        BrowserDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        _processControlPort = processControlPort;
        _settingsPort = settingsPort;
        _fileSystemPort = fileSystemPort;
        _processService = processService;
        _storagePaths = storagePaths;
        _logger = logger;

        Type = descriptor.Type;
        DisplayName = descriptor.DisplayName;
        DownloadUrl = descriptor.DownloadUrl;
        ExtensionInstallUrl = descriptor.ExtensionInstallUrl;
        IconPath = descriptor.IconPath;
        ProcessName = descriptor.ProcessName;
        RegistryKeyVersion = descriptor.RegistryKeyVersion;
    }

    public bool IsInstalled
    {
        get
        {
            return RetrieveExecutablePaths().Any(path => _fileSystemPort.FileExists(path));
        }
    }

    // Unknown counts as running: otherwise the alive check would start the browser again every few seconds and the
    // cleanup would delete the files of a browser that still uses them.
    public bool IsRunning
    {
        get
        {
            IReadOnlyList<int>? processes = _processService.FindProfileProcesses(ProcessExecutableName, ProfileDirectory);
            return processes is not { Count: 0 };
        }
    }

    public virtual string BrowserVersion
    {
        get
        {
            object? rawVersionValue = _settingsPort.GetUserValue(RegistryKeyVersion, VersionValueName)
                                   ?? _settingsPort.GetUserValue(RegistryKeyVersion, CurrentVersionValueName);

            return CleanVersionString(rawVersionValue?.ToString());
        }
    }

    public string DisplayName { get; }
    public string DownloadUrl { get; }
    public string ExtensionInstallUrl { get; }
    public string IconPath { get; }
    protected string ProcessName { get; }
    protected string RegistryKeyVersion { get; }

    public BrowserType Type { get; }

    /// <summary>
    /// Directory of the dedicated eBRestarter profile of this browser.
    /// </summary>
    protected string ProfileDirectory
    {
        get { return _fileSystemPort.CombinePaths(_storagePaths.RetrieveBrowserProfilesPath(), Type.ToString()); }
    }

    private string ProcessExecutableName
    {
        get { return ProcessName + ExecutableExtension; }
    }

    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<int>? processIds = _processService.FindProfileProcesses(ProcessExecutableName, ProfileDirectory);

        // Without a list of the processes none can be closed safely: closing by name would hit the user's own windows.
        if (processIds is null or { Count: 0 })
        {
            return;
        }

        await _processService.CloseAsync(processIds, CloseGracePeriod, cancellationToken).ConfigureAwait(false);
    }

    public abstract bool IsExtensionInstalled(string? extensionId = null);

    public abstract BrowserPaths ResolvePaths();

    public bool Start(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        if (TryRetrieveExecutablePath(out string? exePath) is false)
        {
            _logger.LogBrowserExecutableMissing(Type);

            return false;
        }

        try
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                string maskedUrl = LogRedaction.MaskUrlUserSegment(url);
                _logger.LogStartingBrowser(Type, maskedUrl);
            }

            string profileDirectory = ProfileDirectory;

            if (_fileSystemPort.DirectoryExists(profileDirectory) is false)
            {
                _fileSystemPort.CreateDirectory(profileDirectory);
            }

            // False if Windows refused the start, for example because AppLocker or Smart App Control blocks the browser.
            return _processControlPort.OpenUrlInBrowser(exePath, BuildStartArguments(profileDirectory, $"\"{url.Trim()}\""));
        }
        catch (Exception exception)
        {
            _logger.LogBrowserStartFailed(exception, Type);

            return false;
        }
    }

    /// <summary>
    /// Command line that opens <paramref name="quotedUrl"/> in the profile <paramref name="profileDirectory"/>.
    /// </summary>
    protected abstract string BuildStartArguments(string profileDirectory, string quotedUrl);

    protected abstract List<string> RetrieveExecutablePaths();

    protected void AddPathFromUninstallKey(
        List<string> paths,
        string subKey,
        string exeName,
        bool isHklm)
    {
        ArgumentNullException.ThrowIfNull(paths);

        object? installLocationValue = ReadRegistryValue(isHklm, subKey, InstallLocationValueName);

        if (installLocationValue?.ToString() is not { Length: > 0 } installLocation)
        {
            return;
        }

        string fullPath = _fileSystemPort.CombinePaths(installLocation, exeName);

        paths.Add(fullPath);
    }

    protected object? ReadRegistryValue(bool isHklm, string subKey, string valueName)
    {
        if (isHklm)
        {
            return _settingsPort.GetSystemValue(subKey, valueName);
        }

        return _settingsPort.GetUserValue(subKey, valueName);
    }

    protected virtual string CleanVersionString(string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return DefaultVersion;
        }

        string cleanRaw = rawVersion.Trim();

        try
        {
            Match match = VersionRegex().Match(cleanRaw);

            if (match.Success)
            {
                return match.Value;
            }
        }
        catch (RegexMatchTimeoutException exception)
        {
            _logger.LogBrowserVersionParsingTimedOut(exception, Type);

            return DefaultVersion;
        }

        return rawVersion;
    }

    protected bool TryRetrieveExecutablePath([NotNullWhen(true)] out string? executablePath)
    {
        executablePath = RetrieveExecutablePaths().FirstOrDefault(path => _fileSystemPort.FileExists(path));

        return executablePath is not null;
    }


    // RegexOptions.NonBacktracking is omitted because [GeneratedRegex] cannot source-generate it (SYSLIB1044),
    // and this single anchored character class cannot backtrack.
    [GeneratedRegex(@"^[\d\.]+", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex VersionRegex();
}
