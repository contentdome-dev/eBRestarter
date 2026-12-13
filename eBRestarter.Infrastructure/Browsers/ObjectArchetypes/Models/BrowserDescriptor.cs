using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;

public record BrowserDescriptor
{
    public required BrowserType Type { get; init; }

    public required string DisplayName { get; init; }

    public required string DownloadUrl { get; init; }

    public required string ExtensionInstallUrl { get; init; }

    public required string IconPath { get; init; }

    public required string ProcessName { get; init; }

    public required string RegistryKeyVersion { get; init; }
}
