using System.Text.Json;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Extensions;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Serialization;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

/// <summary>
/// Reads and writes <c>tab_restarter_config.json</c>, which the TabRestarter extension reads on startup.
/// </summary>
public sealed class AdapterTabRestarterConfigRepository : IOutboundPortTabRestarterConfigRepository
{
    private const string EnglishCode = "EN";
    private const string GermanCode = "DE";

    private readonly IOutboundPortBrowserExtensionPathProvider _pathProvider;
    private readonly IOutboundPortFileSystem _fileSystem;
    private readonly ILogger<AdapterTabRestarterConfigRepository> _logger;

    public AdapterTabRestarterConfigRepository(
        IOutboundPortBrowserExtensionPathProvider pathProvider,
        IOutboundPortFileSystem fileSystem,
        ILogger<AdapterTabRestarterConfigRepository> logger)
    {
        _pathProvider = pathProvider;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    public TabRestarterSettings? Load()
    {
        string path = ConfigFilePath;

        if (_fileSystem.FileExists(path) is false)
        {
            return null;
        }

        try
        {
            ExtensionConfig? extensionConfig = JsonSerializer.Deserialize(_fileSystem.ReadAllText(path), TabRestarterJsonContext.Default.ExtensionConfig);

            if (extensionConfig is null)
            {
                return null;
            }

            TabRestarterLanguage language = string.Equals(extensionConfig.LANGUAGE, EnglishCode, StringComparison.OrdinalIgnoreCase)
                ? TabRestarterLanguage.English
                : TabRestarterLanguage.German;

            return new TabRestarterSettings(language, extensionConfig.ZIEL_URL, TimeSpan.FromMilliseconds(extensionConfig.WARTEZEIT_MS));
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            _logger.LogConfigUnreadable(exception, path);

            return null;
        }
    }

    public void Save(TabRestarterSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string folder = _pathProvider.RetrieveExtensionFolderPath();

        if (_fileSystem.DirectoryExists(folder) is false)
        {
            _fileSystem.CreateDirectory(folder);
        }

        ExtensionConfig extensionConfig = new()
        {
            LANGUAGE = settings.Language == TabRestarterLanguage.English ? EnglishCode : GermanCode,
            ZIEL_URL = settings.TargetUrl,
            // A wait time that does not fit fails instead of being cut to the largest number.
            WARTEZEIT_MS = checked((int)settings.WaitTime.TotalMilliseconds),
        };

        _fileSystem.WriteAllText(ConfigFilePath, JsonSerializer.Serialize(extensionConfig, TabRestarterJsonContext.Default.ExtensionConfig));
    }

    private string ConfigFilePath
    {
        get { return _fileSystem.CombinePaths(_pathProvider.RetrieveExtensionFolderPath(), TabRestarterExtensionFiles.ConfigFileName); }
    }
}
