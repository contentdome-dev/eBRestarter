namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortOsProcessControl
{
    void RunInstaller(string installerPath);
    void StartExecutable(string exeFilePath);

    /// <summary>Starts the file and waits until it exits.</summary>
    /// <returns>The exit code, or <see langword="null"/> if no process was started.</returns>
    Task<int?> StartExecutableAsync(string exeFilePath);

    void OpenDirectoryInFileBrowser(string folderPath);

    /// <summary>Starts the browser with the given arguments.</summary>
    /// <returns><see langword="false"/> if Windows could not start it, for example because a policy blocks it.</returns>
    bool OpenUrlInBrowser(string exeFilePath, string arguments);

    /// <summary>
    /// Asks every program with a window to close and waits up to <paramref name="timeoutMilliseconds"/> for them.
    /// A program that cannot be waited for, such as one running with administrator rights, is skipped.
    /// </summary>
    Task CloseAllOpenProgramsAsync(int timeoutMilliseconds);

    /// <summary>Restarts the computer at once.</summary>
    /// <returns><see langword="true"/> if Windows accepted the restart.</returns>
    bool ShutdownComputer();
}
