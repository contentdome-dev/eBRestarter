using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Infrastructure.Settings.BehavioralComponents.Serialization;

namespace eBRestarter.Infrastructure.Settings.Adapters.Outbound;

/// <summary>
/// Stores the settings as JSON in the application data folder.
/// </summary>
/// <remarks>
/// Writes are atomic (temporary file + replace) and keep the previous version as <c>.bak</c>.
/// The application restarts the computer on a schedule, so an interrupted write is a realistic case:
/// a corrupted file falls back to the backup, then to the defaults, and is kept as <c>.corrupt</c> for analysis.
/// </remarks>
public sealed partial class AdapterEVRestarterConfigRepository
    : IOutboundPortEVisitorConfigRepository
{
    private const string BackupSuffix = ".bak";
    private const string CorruptSuffixPattern = ".corrupt-{0:yyyyMMdd-HHmmss}";
    private const int ReadAttempts = 3;

    // A virus scanner or a backup may hold the file for a moment; reading it again soon usually works.
    private static readonly TimeSpan ReadRetryDelay = TimeSpan.FromMilliseconds(100);

    private readonly IOutboundPortFileSystem _fileSystem;
    private readonly ILogger<AdapterEVRestarterConfigRepository> _logger;
    private readonly IOutboundPortOsAppPathProvider _pathProvider;
    private readonly TimeProvider _timeProvider;

    public AdapterEVRestarterConfigRepository(
        IOutboundPortOsAppPathProvider pathProvider,
        IOutboundPortFileSystem fileSystem,
        TimeProvider timeProvider,
        ILogger<AdapterEVRestarterConfigRepository> logger)
    {
        _pathProvider = pathProvider;
        _fileSystem = fileSystem;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public AppConfig LoadConfig()
    {
        string filePath = _pathProvider.RetrieveConfigFilePath();
        string backupPath = filePath + BackupSuffix;

        if (!_fileSystem.FileExists(filePath))
        {
            return RestoreBackupOrCreateDefault(backupPath, filePath);
        }

        if (TryRead(filePath, out AppConfig? config))
        {
            return config;
        }

        MoveCorruptFileAside(filePath);

        return RestoreBackupOrCreateDefault(backupPath, filePath);
    }

    public void SaveConfig(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        string filePath = _pathProvider.RetrieveConfigFilePath();

        try
        {
            string? directory = _fileSystem.GetDirectoryName(filePath);

            if (!string.IsNullOrEmpty(directory) && !_fileSystem.DirectoryExists(directory))
            {
                _fileSystem.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(config, AppConfigJsonContext.Default.AppConfig);
            _fileSystem.WriteAllTextAtomic(filePath, json, filePath + BackupSuffix);

            LogConfigurationSaved(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"Failed to save configuration to '{filePath}'.", exception);
        }
    }

    private bool TryRead(string path, out AppConfig config)
    {
        try
        {
            string json = ReadWithRetry(path);
            AppConfig? parsed = JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig);

            if (parsed is not null)
            {
                config = Normalize(parsed);
                return true;
            }
        }
        catch (JsonException exception)
        {
            LogConfigurationCorrupted(exception, path);
        }

        config = new AppConfig();
        return false;
    }

    private string ReadWithRetry(string path)
    {
        for (int attempt = 1; attempt < ReadAttempts; attempt++)
        {
            try
            {
                return _fileSystem.ReadAllText(path);
            }
            catch (IOException exception) when (exception is not FileNotFoundException and not DirectoryNotFoundException)
            {
                LogConfigurationReadRetried(exception, path);
                Thread.Sleep(ReadRetryDelay);
            }
        }

        // The last attempt passes a lasting failure on.
        return _fileSystem.ReadAllText(path);
    }

    // Files written by older versions may contain explicit nulls for the nested sections, and edited files values the
    // options do not offer. Normalizing them here lets the options show exactly the values the app works with.
    private static AppConfig Normalize(AppConfig config)
    {
        return config with
        {
            Username = config.Username ?? string.Empty,
            Browser = (config.Browser ?? new BrowserSettings()).Normalize(),
            Settings = (config.Settings ?? new GeneralSettings()).Normalize(),
            Computer = (config.Computer ?? new ComputerRestartSettings()).Normalize(),
        };
    }

    private AppConfig RestoreBackupOrCreateDefault(string backupPath, string filePath)
    {
        if (_fileSystem.FileExists(backupPath) && TryRead(backupPath, out AppConfig? backup))
        {
            return RestoreFromBackup(backup, filePath);
        }

        return CreateDefault(filePath);
    }

    private AppConfig RestoreFromBackup(AppConfig backup, string filePath)
    {
        LogConfigurationRestoredFromBackup(filePath);
        SaveConfig(backup);
        return backup;
    }

    private AppConfig CreateDefault(string filePath)
    {
        LogConfigurationCreated(filePath);
        AppConfig defaults = new();
        SaveConfig(defaults);
        return defaults;
    }

    private void MoveCorruptFileAside(string filePath)
    {
        string corruptPath = filePath + string.Format(CultureInfo.InvariantCulture, CorruptSuffixPattern, _timeProvider.GetLocalNow());

        try
        {
            _fileSystem.MoveFile(filePath, corruptPath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogCorruptFileNotMoved(exception, filePath);
        }
    }

    [LoggerMessage(EventId = LogEventIds.Configuration.ConfigurationReadRetried, Level = LogLevel.Debug,
        Message = "The configuration file {Path} is locked; reading it again.")]
    private partial void LogConfigurationReadRetried(Exception exception, string path);

    [LoggerMessage(EventId = LogEventIds.Configuration.ConfigurationSaved, Level = LogLevel.Debug,
        Message = "Configuration saved to {Path}.")]
    private partial void LogConfigurationSaved(string path);

    [LoggerMessage(EventId = LogEventIds.Configuration.ConfigurationInvalidJson, Level = LogLevel.Warning,
        Message = "The configuration file {Path} contains invalid JSON.")]
    private partial void LogConfigurationCorrupted(Exception exception, string path);

    [LoggerMessage(EventId = LogEventIds.Configuration.ConfigurationRestored, Level = LogLevel.Warning,
        Message = "The configuration {Path} was restored from its backup.")]
    private partial void LogConfigurationRestoredFromBackup(string path);

    [LoggerMessage(EventId = LogEventIds.Configuration.ConfigurationReset, Level = LogLevel.Warning,
        Message = "No readable configuration found; default settings were written to {Path}.")]
    private partial void LogConfigurationCreated(string path);

    [LoggerMessage(EventId = LogEventIds.Configuration.ConfigurationLoadFailed, Level = LogLevel.Warning,
        Message = "The corrupted configuration file {Path} could not be moved aside.")]
    private partial void LogCorruptFileNotMoved(Exception exception, string path);
}
