namespace eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;

public record SystemInformationResponse(
    string ProcessorName,
    string GraphicsCardName,
    string InstalledRam,
    string OsEdition,
    string OsDisplayVersion,
    string OsBuildVersion,
    string StandardBrowserName
);


