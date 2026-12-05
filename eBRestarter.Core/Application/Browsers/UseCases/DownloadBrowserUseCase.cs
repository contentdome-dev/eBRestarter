using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Platform.Ports.Outbound;

namespace eBRestarter.Core.Application.Browsers.UseCases;

public sealed class DownloadBrowserUseCase(
    IOutboundPortHttpDownload downloadService,
    IOutboundPortFileSystem fileSystemPort,
    IOutboundPortApplicationLogger<DownloadBrowserUseCase> logger,
    IOutboundPortOsAppPathProvider pathProvider,
    IOutboundPortOsProcessControl processControlPort,
    IOutboundPortExecutableSignatureVerifier signatureVerifier)
{
    private const string InstallerFileNameSuffix = "_Installer.exe";
    private const string UntrustedInstallerExceptionMessage = "The downloaded browser installer does not carry a valid, trusted code signature and was not executed.";

    private readonly IOutboundPortHttpDownload _downloadService = downloadService;
    private readonly IOutboundPortFileSystem _fileSystemPort = fileSystemPort;
    private readonly IOutboundPortApplicationLogger<DownloadBrowserUseCase> _logger = logger;
    private readonly IOutboundPortOsAppPathProvider _pathProvider = pathProvider;
    private readonly IOutboundPortOsProcessControl _processControlPort = processControlPort;
    private readonly IOutboundPortExecutableSignatureVerifier _signatureVerifier = signatureVerifier;

    public void CleanupPartialDownload(string browserName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(browserName);

        try
        {
            var downloadPath = ResolveDownloadPath(browserName);

            if (_fileSystemPort.FileExists(downloadPath))
            {
                _fileSystemPort.DeleteFile(downloadPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            _logger.LogWarning(
                LogEventIds.Update.BrowserInstallerCleanupFailed,
                exception,
                "Partial installer download for {BrowserName} could not be removed.",
                browserName);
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
        var downloadPath = ResolveDownloadPath(browserName);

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
        var downloadsFolder = _pathProvider.RetrieveDownloadsPath();
        var fileName = $"{browserName}{InstallerFileNameSuffix}";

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
            _logger.LogWarning(
                LogEventIds.Update.BrowserInstallerCleanupFailed,
                exception,
                "The browser installer could not be deleted after it ran.");
        }
    }
}
