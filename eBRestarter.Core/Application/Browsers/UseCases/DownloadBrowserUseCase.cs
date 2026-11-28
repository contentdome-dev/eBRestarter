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

    public Task StartInstallerAsync(string installerPath)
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

    private async Task StartInstallerCoreAsync(string installerPath)
    {
        if (!_signatureVerifier.IsTrustedPublisher(installerPath))
        {
            _fileSystemPort.DeleteFile(installerPath);

            throw new InvalidOperationException(UntrustedInstallerExceptionMessage);
        }

        await _processControlPort.StartExecutableAsync(installerPath).ConfigureAwait(false);
    }
}
