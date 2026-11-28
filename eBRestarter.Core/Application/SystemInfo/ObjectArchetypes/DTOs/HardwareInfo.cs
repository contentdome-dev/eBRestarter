namespace eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;

public sealed record HardwareInfo
{
    public string ProcessorName { get; init; } = "Unknown";

    public string GraphicsCardName { get; init; } = "Unknown";

    public string InstalledRam { get; init; } = "0 bytes";
}