namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortOsProcessControl
{
    void RunInstaller(string installerPath);
    void StartExecutable(string exeFilePath);
    Task StartExecutableAsync(string exeFilePath);
    void OpenDirectoryInFileBrowser(string folderPath);
    void OpenUrlInBrowser(string exeFilePath, string arguments);
    Task CloseAllOpenProgramsAsync(int timeoutMilliseconds);
    void ShutdownComputer();
}
