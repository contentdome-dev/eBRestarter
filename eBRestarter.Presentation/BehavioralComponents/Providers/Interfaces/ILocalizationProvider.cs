namespace eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;

/// <summary>
/// Localized UI texts from the resource files (Strings/*/Resources.resw).
/// </summary>
public interface ILocalizationProvider
{
    string RetrieveString(string key);
}
