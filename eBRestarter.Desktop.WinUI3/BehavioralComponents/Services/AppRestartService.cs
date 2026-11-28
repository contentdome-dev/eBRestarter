using Microsoft.Windows.AppLifecycle;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class AppRestartService : IAppRestarter
{
    public void Restart() => AppInstance.Restart(string.Empty);
}
