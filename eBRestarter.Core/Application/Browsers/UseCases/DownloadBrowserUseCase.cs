using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Application.Browsers.UseCases;

public sealed partial class DownloadBrowserUseCase
{
    private const string InstallerFileNameSuffix = "_Installer.exe";
    private const string UntrustedInstallerExceptionMessage = "The downloaded browser installer does not carry a valid, trusted code signature and was not executed.";

    private readonly IOutboundPortHttpDownload _downloadService;
    private readonly IOutboundPortFileSystem _fileSystemPort;
    private readonly ILogger<DownloadBrowserUseCase> _logger;
    private readonly IOutboundPortOsAppPathProvider _pathProvider;
    private readonly IOutboundPortOsProcessControl _processControlPort;
    private readonly IOutboundPortExecutableSignatureVerifier _signatureVerifier;

    public DownloadBrowserUseCase(
        IOutboundPortHttpDownload downloadService,
        IOutboundPortFileSystem fileSystemPort,
        ILogger<DownloadBrowserUseCase> logger,
        IOutboundPortOsAppPathProvider pathProvider,
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortExecutableSignatureVerifier signatureVerifier)
    {
        _downloadService = downloadService;
        _fileSystemPort = fileSystemPort;
        _logger = logger;
        _pathProvider = pathProvider;
        _processControlPort = processControlPort;
        _signatureVerifier = signatureVerifier;
    }

    public void CleanupPartialDownload(string browserName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(browserName);

        try
        {
            string downloadPath = ResolveDownloadPath(browserName);

            if (_fileSystemPort.FileExists(downloadPath))
            {
                _fileSystemPort.DeleteFile(downloadPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            LogPartialDownloadCleanupFailed(_logger, exception, browserName);
        }
    }

    public Task<string> DownloadInstallerAsync(
        string browserName,
        string downloadUrl,
        IProgress<DownloadProgressStatus> progress,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(browserName);
        ArgumentException.ThrowIfNullOrWhiteSpace(downloadUrl);
        ArgumentNullException.ThrowIfNull(progress);

        return DownloadInstallerCoreAsync(browserName, downloadUrl, progress, cancellationToken);
    }

    /// <summary>Starts the installer, waits for it and then deletes it.</summary>
    /// <returns><see langword="true"/> if the installer ended successfully; <see langword="false"/> if it was cancelled or failed.</returns>
    /// <exception cref="InvalidOperationException">The installer is not signed by a trusted publisher, or Windows could not start it.</exception>
    public Task<bool> StartInstallerAsync(string installerPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installerPath);

        return StartInstallerCoreAsync(installerPath);
    }

    private async Task<string> DownloadInstallerCoreAsync(
        string browserName,
        string downloadUrl,
        IProgress<DownloadProgressStatus> progress,
        CancellationToken cancellationToken)
    {
        string downloadPath = ResolveDownloadPath(browserName);

        _fileSystemPort.CreateDirectory(_pathProvider.RetrieveDownloadsPath());

        await _downloadService.DownloadFileAsync(
            downloadUrl,
            downloadPath,
            progress,
            cancellationToken).ConfigureAwait(false);

        return downloadPath;
    }

    private string ResolveDownloadPath(string browserName)
    {
        string downloadsFolder = _pathProvider.RetrieveDownloadsPath();
        string fileName = $"{browserName}{InstallerFileNameSuffix}";

        return _fileSystemPort.CombinePaths(downloadsFolder, fileName);
    }

    private async Task<bool> StartInstallerCoreAsync(string installerPath)
    {
        try
        {
            // Open from the check of the signature until the installer has ended: in between no other program can
            // replace the checked file with another one.
            using (_fileSystemPort.OpenRead(installerPath))
            {
                if (!_signatureVerifier.IsTrustedPublisher(installerPath))
                {
                    throw new InvalidOperationException(UntrustedInstallerExceptionMessage);
                }

                // A cancelled installation or one that failed ends with an exit code other than 0; null means not started.
                int? exitCode = await _processControlPort.StartExecutableAsync(installerPath).ConfigureAwait(false);

                return exitCode == 0;
            }
        }
        finally
        {
            DeleteInstaller(installerPath);
        }
    }

    private void DeleteInstaller(string installerPath)
    {
        try
        {
            _fileSystemPort.DeleteFile(installerPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogInstallerCleanupFailed(_logger, exception);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Update.BrowserPartialDownloadCleanupFailed,
        Level = LogLevel.Warning,
        Message = "Partial installer download for {BrowserName} could not be removed.")]
    private static partial void LogPartialDownloadCleanupFailed(ILogger logger, Exception exception, string browserName);

    [LoggerMessage(
        EventId = LogEventIds.Update.BrowserInstallerCleanupFailed,
        Level = LogLevel.Warning,
        Message = "The browser installer could not be deleted after it ran.")]
    private static partial void LogInstallerCleanupFailed(ILogger logger, Exception exception);
}
