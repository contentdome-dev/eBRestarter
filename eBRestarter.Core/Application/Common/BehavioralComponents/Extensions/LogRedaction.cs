using System.Text;

namespace eBRestarter.Application.Common.BehavioralComponents.Extensions;

public static class LogRedaction
{
    private const string EmptyMarker = "(empty)";
    private const string MaskSuffix = "***";
    private const string RedactedSegmentMarker = "***";
    private const string UserProfileMarker = "%USERPROFILE%";

    /// <summary>
    /// Replaces the user profile folder in a log line with %USERPROFILE%, also in its JSON form with doubled
    /// backslashes. The name of that folder usually is the Windows user name.
    /// </summary>
    public static string MaskUserProfilePath(string text, string? userProfilePath)
    {
        ArgumentNullException.ThrowIfNull(text);

        string? profile = userProfilePath?.TrimEnd('\\', '/');

        if (string.IsNullOrEmpty(profile))
        {
            return text;
        }

        string masked = ReplaceWholeFolder(text, profile.Replace(@"\", @"\\", StringComparison.Ordinal));

        return ReplaceWholeFolder(masked, profile);
    }

    // Only a whole folder name is replaced: for the profile "C:\Users\Al", "C:\Users\Alex" is another folder.
    // Most log lines contain no profile path; they are returned as they are, without a copy.
    private static string ReplaceWholeFolder(string text, string folder)
    {
        StringBuilder? builder = null;

        int copiedUpTo = 0;

        int index = text.IndexOf(folder, StringComparison.OrdinalIgnoreCase);

        while (index >= 0)
        {
            int end = index + folder.Length;

            if (end == text.Length || IsFolderNameCharacter(text[end]) is false)
            {
                if (builder is null)
                {
                    builder = new StringBuilder(text.Length);
                }

                builder.Append(text, copiedUpTo, index - copiedUpTo).Append(UserProfileMarker);

                copiedUpTo = end;
            }

            index = text.IndexOf(folder, end, StringComparison.OrdinalIgnoreCase);
        }

        if (builder is null)
        {
            return text;
        }

        return builder.Append(text, copiedUpTo, text.Length - copiedUpTo).ToString();
    }

    private static bool IsFolderNameCharacter(char character)
    {
        return char.IsLetterOrDigit(character) || character is '.' or '-' or '_';
    }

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

        if (Uri.TryCreate(url.Trim('"'), UriKind.Absolute, out Uri? parsedUrl) is false)
        {
            return RedactedSegmentMarker;
        }

        // Scheme, host and port only: user information before the host is dropped, the query is never logged.
        string schemeAndServer = parsedUrl.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);

        // The user segment is the last segment that is not empty, also when the path ends with a separator.
        string path = parsedUrl.AbsolutePath.TrimEnd('/');

        int lastSeparatorIndex = path.LastIndexOf('/');

        if (lastSeparatorIndex < 0)
        {
            return $"{schemeAndServer}/";
        }

        string pathWithoutLastSegment = path[..(lastSeparatorIndex + 1)];

        return $"{schemeAndServer}{pathWithoutLastSegment}{RedactedSegmentMarker}";
    }
}
