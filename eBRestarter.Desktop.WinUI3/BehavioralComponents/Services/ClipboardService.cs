using System.Runtime.InteropServices;
using System.Threading;
using Windows.ApplicationModel.DataTransfer;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class ClipboardService : IClipboardService
{
    private const int Attempts = 3;
    private const int ClipboardBusyHResult = unchecked((int)0x800401D0);
    private const int RetryDelayMilliseconds = 50;

    public bool TrySetText(string text)
    {
        var dataPackage = new DataPackage();
        dataPackage.SetText(text);

        // Another program (a clipboard manager, a remote desktop session) may hold the clipboard for a moment.
        for (int attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                Clipboard.SetContent(dataPackage);

                // Without Flush the text would disappear from the clipboard when eBRestarter ends.
                Clipboard.Flush();
                return true;
            }
            catch (COMException exception) when (exception.HResult == ClipboardBusyHResult && attempt < Attempts)
            {
                Thread.Sleep(RetryDelayMilliseconds);
            }
            catch (COMException exception) when (exception.HResult == ClipboardBusyHResult)
            {
                return false;
            }
        }

        return false;
    }
}
