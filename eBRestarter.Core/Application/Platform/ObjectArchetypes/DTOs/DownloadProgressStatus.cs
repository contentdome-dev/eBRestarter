namespace eBRestarter.Core.Application.Platform.ObjectArchetypes.DTOs;

public sealed record DownloadProgressStatus(long BytesReceived, long TotalBytes, double Percentage);
