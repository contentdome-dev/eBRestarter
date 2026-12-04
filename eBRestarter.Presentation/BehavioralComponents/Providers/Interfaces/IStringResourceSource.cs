namespace eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;

/// <summary>
/// Raw access to the string resources of the app (Strings/*/Resources.resw) and to the UI language the user chose,
/// without caching or fallbacks. <see cref="LocalizationProvider"/> adds both.
/// </summary>
public interface IStringResourceSource
{
    /// <summary>The UI language the user chose for the app; empty when the language of Windows applies.</summary>
    string LanguageOverride { get; }

    /// <summary>Resolves the following lookups for <paramref name="language"/>.</summary>
    void UseLanguage(string language);

    /// <summary>
    /// Returns the text of <paramref name="key"/> in the current language, or <see langword="null"/> if the resource has
    /// no text. Throws if the lookup itself fails, for example because the key is unknown.
    /// </summary>
    string? FindString(string key);
}
