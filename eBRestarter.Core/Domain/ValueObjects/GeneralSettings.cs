using System.Text;

namespace eBRestarter.Core.Domain.ValueObjects;

/// <summary>
/// General application settings and the eBesucher API credentials.
/// </summary>
public sealed record GeneralSettings
{
    public string Theme { get; init; } = "Light";

    /// <summary>
    /// Index of the UI language: 0 = German, 1 = English.
    /// </summary>
    public int Language { get; init; }

    public bool StartWithWindows { get; init; }

    public bool StartRestarterWithProgramStart { get; init; }

    public string ApiUsername { get; init; } = string.Empty;

    /// <summary>
    /// API key in plain text. The configuration repository encrypts it before it is written to disk.
    /// </summary>
    public string ApiKey { get; init; } = string.Empty;

    public bool HasApiCredentials => !string.IsNullOrWhiteSpace(ApiUsername) && !string.IsNullOrWhiteSpace(ApiKey);

    public GeneralSettings WithApiCredentials(string username, string apiKey) => this with { ApiUsername = username, ApiKey = apiKey };

    public GeneralSettings WithoutApiCredentials() => this with { ApiUsername = string.Empty, ApiKey = string.Empty };

    // Keeps the API key out of ToString() output (logs, debugger displays).
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Theme = {Theme}, Language = {Language}, StartWithWindows = {StartWithWindows}, ");
        builder.Append($"StartRestarterWithProgramStart = {StartRestarterWithProgramStart}, HasApiCredentials = {HasApiCredentials}");
        return true;
    }
}
