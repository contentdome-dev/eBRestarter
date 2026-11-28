namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

public interface IUiTimer
{
    event EventHandler? Tick;

    void Start();

    void Stop();
}
