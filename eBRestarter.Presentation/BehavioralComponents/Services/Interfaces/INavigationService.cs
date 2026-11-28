namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

public interface INavigationService
{
    /// <summary>Navigates to the page registered under <paramref name="key"/>.</summary>
    bool NavigateTo(string key, object? parameter = null);
}
