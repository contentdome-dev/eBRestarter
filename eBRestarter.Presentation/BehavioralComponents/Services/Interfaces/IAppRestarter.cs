namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

public interface IAppRestarter
{
    /// <summary>Restarts the application (for example to apply a new UI language).</summary>
    /// <returns>
    /// Only returns if Windows refused the restart, then <see langword="false"/>; on success the process ends.
    /// </returns>
    bool TryRestart();
}
