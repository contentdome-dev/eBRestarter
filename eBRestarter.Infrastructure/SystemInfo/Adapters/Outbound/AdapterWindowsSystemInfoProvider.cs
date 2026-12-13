using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Infrastructure.SystemInfo.BehavioralComponents.Extensions;
using Microsoft.Extensions.Logging;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed class AdapterWindowsSystemInfoProvider : IOutboundPortSystemInfoProvider
{
    private const string BrowserNameBrave = "Brave";
    private const string BrowserNameChrome = "Chrome";
    private const string BrowserNameEdge = "Edge";
    private const string BrowserNameFirefox = "Firefox";
    private const string BrowserNameOpera = "Opera";
    private const string DefaultBrowserFallbackText = "-";
    private const string DisplayVersionValueName = "DisplayVersion";
    private const string ErrorReadingOsBuildVersionLogMessage = "Error reading the OS build version.";
    private const string ErrorReadingOsDisplayVersionLogMessage = "Error reading the OS display version.";
    private const string ErrorVersionFallback = "Error";
    private const string ProgIdKeywordBrave = "Brave";
    private const string ProgIdKeywordChrome = "ChromeHTML";
    private const string ProgIdKeywordEdge = "MSEdge";
    private const string ProgIdKeywordFirefox = "Firefox";
    private const string ProgIdKeywordOpera = "Opera";
    private const string ProgIdValueName = "ProgId";
    private const string RegistryPathCurrentVersion = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const string RegistryPathUserChoiceHttp = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice";
    private const string RegistryPathUserChoiceHttps = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice";
    private const string UbrValueName = "UBR";
    private const string UnknownVersionFallback = "Unknown";

    private readonly ILogger<AdapterWindowsSystemInfoProvider> _logger;
    private readonly IOutboundPortSystemConfigurationRepository _registry;


    public AdapterWindowsSystemInfoProvider(
        ILogger<AdapterWindowsSystemInfoProvider> logger,
        IOutboundPortSystemConfigurationRepository registry)
    {
        _logger = logger;
        _registry = registry;
    }


    public bool IsUserAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();

        WindowsPrincipal principal = new(identity);

        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public string RetrieveCurrentUserName()
    {
        return Environment.UserName;
    }

    public string RetrieveCurrentDomainName()
    {
        return Environment.UserDomainName;
    }

    public string RetrieveCurrentOsBuildVersion()
    {
        try
        {
            object? rawUpdateBuildRevision = _registry.GetSystemValue(RegistryPathCurrentVersion, UbrValueName);

            string updateBuildRevision = rawUpdateBuildRevision?.ToString() ?? "0";

            return $"{Environment.OSVersion.Version.Build}.{updateBuildRevision}";
        }
        catch (Exception exception)
        {
            _logger.LogOsVersionReadFailed(exception, ErrorReadingOsBuildVersionLogMessage);

            return ErrorVersionFallback;
        }
    }

    public string RetrieveCurrentOsDisplayVersion()
    {
        try
        {
            object? versionObj = _registry.GetSystemValue(RegistryPathCurrentVersion, DisplayVersionValueName);

            string? version = versionObj?.ToString();

            if (string.IsNullOrWhiteSpace(version))
            {
                return UnknownVersionFallback;
            }

            return version;
        }
        catch (Exception exception)
        {
            _logger.LogOsVersionReadFailed(exception, ErrorReadingOsDisplayVersionLogMessage);

            return ErrorVersionFallback;
        }
    }

    public string RetrieveCurrentStandardBrowserName()
    {
        string? progIdHttp = GetRegistryValueAsString(RegistryPathUserChoiceHttp, ProgIdValueName);
        string? progIdHttps = GetRegistryValueAsString(RegistryPathUserChoiceHttps, ProgIdValueName);

        if (string.IsNullOrEmpty(progIdHttp) || string.IsNullOrEmpty(progIdHttps))
        {
            return DefaultBrowserFallbackText;
        }

        if (string.Equals(progIdHttp, progIdHttps, StringComparison.OrdinalIgnoreCase) is false && _logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDifferentBrowsersDetected(progIdHttp, progIdHttps);
        }

        return IdentifyBrowserByProgId(progIdHttp);
    }

    private string? GetRegistryValueAsString(string subKey, string valueName)
    {
        try
        {
            return _registry.GetUserValue(subKey, valueName)?.ToString();
        }
        catch (Exception exception)
        {
            _logger.LogUnableToReadRegistryPath(exception, subKey);
            return null;
        }
    }

    private static string IdentifyBrowserByProgId(string progId)
    {
        return progId switch
        {
            string p when p.Contains(ProgIdKeywordChrome, StringComparison.OrdinalIgnoreCase) => BrowserNameChrome,
            string p when p.Contains(ProgIdKeywordFirefox, StringComparison.OrdinalIgnoreCase) => BrowserNameFirefox,
            string p when p.Contains(ProgIdKeywordEdge, StringComparison.OrdinalIgnoreCase) => BrowserNameEdge,
            string p when p.Contains(ProgIdKeywordOpera, StringComparison.OrdinalIgnoreCase) => BrowserNameOpera,
            string p when p.Contains(ProgIdKeywordBrave, StringComparison.OrdinalIgnoreCase) => BrowserNameBrave,
            _ => DefaultBrowserFallbackText
        };
    }
}
