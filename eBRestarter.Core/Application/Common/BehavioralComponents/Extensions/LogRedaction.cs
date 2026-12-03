using System;

namespace eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;

public static class LogRedaction
{
    private const string EmptyMarker = "(empty)";
    private const string MaskSuffix = "***";
    private const string RedactedSegmentMarker = "***";

    public static string MaskIdentifier(string? identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return EmptyMarker;
        }

        return string.Concat(identifier.AsSpan(0, 1), MaskSuffix);
    }

    public static string MaskUrlUserSegment(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return EmptyMarker;
        }

        if (!Uri.TryCreate(url.Trim('"'), UriKind.Absolute, out Uri? parsedUrl))
        {
            return RedactedSegmentMarker;
        }

        // Scheme, host and port only: user information before the host is dropped, the query is never logged.
        var schemeAndServer = parsedUrl.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);

        // The user segment is the last segment that is not empty, also when the path ends with a separator.
        var path = parsedUrl.AbsolutePath.TrimEnd('/');
        var lastSeparatorIndex = path.LastIndexOf('/');

        if (lastSeparatorIndex < 0)
        {
            return $"{schemeAndServer}/";
        }

        var pathWithoutLastSegment = path[..(lastSeparatorIndex + 1)];

        return $"{schemeAndServer}{pathWithoutLastSegment}{RedactedSegmentMarker}";
    }
}
