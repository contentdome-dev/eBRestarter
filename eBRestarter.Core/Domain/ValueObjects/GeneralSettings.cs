using System.Text;

namespace eBRestarter.Domain.ValueObjects;

/// <summary>
/// General application settings and the eBesucher API credentials.
/// </summary>
public sealed record GeneralSettings
{
    public const int GermanLanguageIndex = 0;
    public const int EnglishLanguageIndex = 1;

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

    public bool HasApiCredentials
    {
        get { return string.IsNullOrWhiteSpace(ApiUsername) is false && string.IsNullOrWhiteSpace(ApiKey) is false; }
    }

    public GeneralSettings WithApiCredentials(string username, string apiKey)
    {
        return this with { ApiUsername = username, ApiKey = apiKey };
    }

    public GeneralSettings WithoutApiCredentials()
    {
        return this with { ApiUsername = string.Empty, ApiKey = string.Empty };
    }

    /// <summary>
    /// Replaces an unknown language index from an edited or older file with German, the language the options then show.
    /// </summary>
    public GeneralSettings Normalize()
    {
        if (Language is GermanLanguageIndex or EnglishLanguageIndex)
        {
            return this;
        }

        return this with { Language = GermanLanguageIndex };
    }

    // Keeps the API key out of ToString() output (logs, debugger displays).
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Theme = {Theme}, Language = {Language}, StartWithWindows = {StartWithWindows}, ");

        builder.Append($"StartRestarterWithProgramStart = {StartRestarterWithProgramStart}, HasApiCredentials = {HasApiCredentials}");

        return true;
    }
}
