using System.Text.Json;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Serialization;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

/// <summary>
/// Reads and writes <c>tab_restarter_config.json</c>, which the TabRestarter extension reads on startup.
/// </summary>
public sealed partial class AdapterTabRestarterConfigRepository(
    IOutboundPortBrowserExtensionPathProvider pathProvider,
    IOutboundPortFileSystem fileSystem,
    ILogger<AdapterTabRestarterConfigRepository> logger) : IOutboundPortTabRestarterConfigRepository
{
    private const string EnglishCode = "EN";
    private const string GermanCode = "DE";

    private readonly IOutboundPortBrowserExtensionPathProvider _pathProvider = pathProvider;
    private readonly IOutboundPortFileSystem _fileSystem = fileSystem;
    private readonly ILogger<AdapterTabRestarterConfigRepository> _logger = logger;

    public TabRestarterSettings? Load()
    {
        string path = ConfigFilePath;

        if (!_fileSystem.FileExists(path))
        {
            return null;
        }

        try
        {
            var dto = JsonSerializer.Deserialize(_fileSystem.ReadAllText(path), TabRestarterJsonContext.Default.ExtensionConfig);

            if (dto is null)
            {
                return null;
            }

            var language = string.Equals(dto.LANGUAGE, EnglishCode, StringComparison.OrdinalIgnoreCase)
                ? TabRestarterLanguage.English
                : TabRestarterLanguage.German;

            return new TabRestarterSettings(language, dto.ZIEL_URL, TimeSpan.FromMilliseconds(dto.WARTEZEIT_MS));
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            LogConfigUnreadable(exception, path);
            return null;
        }
    }

    public void Save(TabRestarterSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string folder = _pathProvider.RetrieveExtensionFolderPath();
        if (!_fileSystem.DirectoryExists(folder))
        {
            _fileSystem.CreateDirectory(folder);
        }

        var dto = new ExtensionConfig
        {
            LANGUAGE = settings.Language == TabRestarterLanguage.English ? EnglishCode : GermanCode,
            ZIEL_URL = settings.TargetUrl,
            // A wait time that does not fit fails instead of being cut to the largest number.
            WARTEZEIT_MS = checked((int)settings.WaitTime.TotalMilliseconds),
        };

        _fileSystem.WriteAllText(ConfigFilePath, JsonSerializer.Serialize(dto, TabRestarterJsonContext.Default.ExtensionConfig));
    }

    private string ConfigFilePath => _fileSystem.CombinePaths(_pathProvider.RetrieveExtensionFolderPath(), TabRestarterExtensionFiles.ConfigFileName);

    [LoggerMessage(EventId = LogEventIds.UserInterface.ExtensionConfigReadFailed, Level = LogLevel.Warning,
        Message = "The TabRestarter configuration {Path} could not be read; defaults are used.")]
    private partial void LogConfigUnreadable(Exception exception, string path);
}
