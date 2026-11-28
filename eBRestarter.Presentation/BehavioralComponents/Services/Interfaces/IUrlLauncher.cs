namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

public interface IUrlLauncher
{
    /// <summary>Opens an http(s) URL in the default browser. Other schemes are rejected.</summary>
    bool OpenUrl(string url);
}
