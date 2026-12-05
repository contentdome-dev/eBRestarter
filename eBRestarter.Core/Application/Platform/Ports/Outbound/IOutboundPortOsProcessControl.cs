namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortOsProcessControl
{
    void RunInstaller(string installerPath);
    void StartExecutable(string exeFilePath);

    /// <summary>Starts the file and waits until it exits.</summary>
    /// <returns>The exit code, or <see langword="null"/> if no process was started.</returns>
    Task<int?> StartExecutableAsync(string exeFilePath);

    void OpenDirectoryInFileBrowser(string folderPath);
    void OpenUrlInBrowser(string exeFilePath, string arguments);
    Task CloseAllOpenProgramsAsync(int timeoutMilliseconds);
    void ShutdownComputer();
}
