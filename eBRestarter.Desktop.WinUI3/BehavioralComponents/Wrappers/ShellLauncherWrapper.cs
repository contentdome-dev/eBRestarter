using System.Diagnostics;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers;

/// <summary>
/// <see cref="IShellLauncher"/> on top of <see cref="Process.Start(ProcessStartInfo)"/> with shell execute.
/// </summary>
public sealed class ShellLauncherWrapper : IShellLauncher
{
    public void Open(string target)
    {
        using Process? startedProcess = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }
}
