namespace eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;

public interface ILanguageHandler
{
    /// <summary>The language the app started with; a new choice applies at the next start.</summary>
    string CurrentLanguageCode { get; }
}
