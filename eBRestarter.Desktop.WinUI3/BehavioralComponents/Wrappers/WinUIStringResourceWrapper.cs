using Microsoft.Windows.ApplicationModel.Resources;
using Microsoft.Windows.Globalization;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers;

/// <summary>
/// <see cref="IStringResourceSource"/> on top of the resource map of the Windows App SDK (Strings/*/Resources.resw).
/// </summary>
public sealed class WinUIStringResourceWrapper : IStringResourceSource
{
    private const string KeyQualifierLanguage = "Language";
    private const string ResourcePathPrefix = "Resources/";

    private readonly ResourceContext _resourceContext;
    private readonly ResourceMap _resourceMap;

    public WinUIStringResourceWrapper()
    {
        ResourceManager resourceManager = new();

        _resourceContext = resourceManager.CreateResourceContext();

        _resourceMap = resourceManager.MainResourceMap;
    }

    public string LanguageOverride
    {
        get { return ApplicationLanguages.PrimaryLanguageOverride; }
    }

    public void UseLanguage(string language)
    {
        _resourceContext.QualifierValues[KeyQualifierLanguage] = language;
    }

    public string? FindString(string key)
    {
        return _resourceMap.GetValue($"{ResourcePathPrefix}{key}", _resourceContext)?.ValueAsString;
    }
}
