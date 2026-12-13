namespace eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;

public sealed record ChromiumBrowserDescriptor : BrowserDescriptor
{
    public required string BrowserRegistryName { get; init; }

    public required string ExeFileName { get; init; }

    public required string ExtensionId { get; init; }

    public required string ProgramFilesSubPath { get; init; }

    public required string UninstallSubKey { get; init; }
}
