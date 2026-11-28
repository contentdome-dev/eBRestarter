namespace eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;

public interface ILanguageHandler
{
    string CurrentLanguageCode { get; }

    void SetLanguageOption(string languageCode);
}
