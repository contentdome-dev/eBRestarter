namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

public interface IClipboardService
{
    /// <summary>Copies <paramref name="text"/> to the clipboard.</summary>
    /// <returns><see langword="false"/> if another program kept the clipboard busy.</returns>
    bool TrySetText(string text);
}
