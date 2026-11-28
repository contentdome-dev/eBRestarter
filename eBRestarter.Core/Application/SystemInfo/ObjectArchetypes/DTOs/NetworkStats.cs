namespace eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;

public sealed record NetworkStats(string Name, long BytesReceived, long BytesSent, bool IsActive);
