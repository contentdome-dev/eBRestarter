using Microsoft.Extensions.Logging;
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Application.Update.Ports.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.Infrastructure.Update.Adapters.Outbound;

public sealed partial class AdapterGitHubUpdateService : IOutboundPortUpdate
{
    private const int DefaultVersionBuild = 0;
    private const int DefaultVersionMajor = 1;
    private const int DefaultVersionMinor = 0;
    private const string DefaultZeroVersionString = "0.0.0";
    private const string DownloadAndInstallFailedExceptionMessage = "Failed to download or install the application update.";
    private const string ExecutableFileExtension = ".exe";
    private const string GitHubApiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
    private const string JsonPropertyAssets = "assets";
    private const string JsonPropertyBody = "body";
    private const string JsonPropertyBrowserDownloadUrl = "browser_download_url";
    private const string JsonPropertyName = "name";
    private const string JsonPropertyPublishedAt = "published_at";
    private const string JsonPropertyTagName = "tag_name";
    private const string RepoName = "eBRestarter";
    private const string RepoOwner = "contentdome-dev";
    private const string TempEnvironmentVariable = "TEMP";
    private const string UpdateFileNameFormat = "eBRestarter_Update_{0}.exe";
    private const char VersionTagPrefix = 'v';

    private const int MaximumUpdateJsonCharacterCount = 1024 * 1024;
    private const string UpdateStagingFolderFormat = "eBRestarter_Update_{0}";

    private static readonly JsonDocumentOptions StrictDocumentOptions = new()
    {
        MaxDepth = 32,
        CommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false
    };

    private static readonly string[] ApprovedDownloadHosts =
    [
        "github.com",
        "www.github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com"
    ];

    private readonly IOutboundPortApplicationLifetime _applicationLifetimeUseCase;
    private readonly IOutboundPortFileSystem _fileSystemPort;
    private readonly IOutboundPortHttpDownload _httpDownloadPort;
    private readonly ILogger<AdapterGitHubUpdateService> _logger;
    private readonly IOutboundPortOsProcessControl _processControlPort;
    private readonly IRestClient _restClientUseCase;
    private readonly IOutboundPortExecutableSignatureVerifier _signatureVerifier;


    public AdapterGitHubUpdateService(
        IOutboundPortApplicationLifetime applicationLifetimeUseCase,
        IOutboundPortFileSystem fileSystemPort,
        IOutboundPortHttpDownload httpDownloadPort,
        ILogger<AdapterGitHubUpdateService> logger,
        IOutboundPortOsProcessControl processControlPort,
        IRestClient restClientUseCase,
        IOutboundPortExecutableSignatureVerifier signatureVerifier)
    {
        _applicationLifetimeUseCase = applicationLifetimeUseCase;
        _fileSystemPort = fileSystemPort;
        _httpDownloadPort = httpDownloadPort;
        _logger = logger;
        _processControlPort = processControlPort;
        _restClientUseCase = restClientUseCase;
        _signatureVerifier = signatureVerifier;
    }


    public async Task<UpdateInfo> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        Version? assemblyVersion = Assembly.GetEntryAssembly()?.GetName().Version;
        Version currentVersion = assemblyVersion ?? new Version(DefaultVersionMajor, DefaultVersionMinor, DefaultVersionBuild);

        ApiRequest request = new()
        {
            Url = GitHubApiUrl,
            Method = Api.ObjectArchetypes.Enums.HttpMethod.GET
        };

        ApiResponse response = await _restClientUseCase.ExecuteGetAsync(request, cancellationToken).ConfigureAwait(false);

        // GitHub answers 404 as long as the repository has no release: then there is simply no update.
        if (response.StatusCode == ResponseCode.NotFound)
        {
            return new UpdateInfo { IsUpdateAvailable = false, CurrentVersion = currentVersion.ToString() };
        }

        if (!response.IsSuccess || string.IsNullOrEmpty(response.Content))
        {
            LogUpdateCheckFailed(_logger, response.StatusCode);

            return new UpdateInfo { CheckFailed = true, CurrentVersion = currentVersion.ToString() };
        }

        if (response.Content.Length > MaximumUpdateJsonCharacterCount)
        {
            LogUpdatePayloadTooLarge(_logger);

            return new UpdateInfo { CheckFailed = true, CurrentVersion = currentVersion.ToString() };
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(response.Content, StrictDocumentOptions);
            JsonElement root = doc.RootElement;

            string tagName = root.GetProperty(JsonPropertyTagName).GetString() ?? DefaultZeroVersionString;
            string cleanVersion = tagName.TrimStart(VersionTagPrefix);

            if (!Version.TryParse(cleanVersion, out Version? latestVersion))
            {
                return new UpdateInfo { IsUpdateAvailable = false, CurrentVersion = currentVersion.ToString() };
            }

            string downloadUrl = string.Empty;

            if (root.TryGetProperty(JsonPropertyAssets, out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assets.EnumerateArray())
                {
                    // Only Setup programs: the update saves and starts the download as .exe, which an .msi package is not.
                    if (asset.GetProperty(JsonPropertyName).GetString() is { } name
                        && name.EndsWith(ExecutableFileExtension, StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty(JsonPropertyBrowserDownloadUrl).GetString() ?? string.Empty;
                        break;
                    }
                }
            }

            bool updateAvailable = latestVersion > currentVersion;

            return new UpdateInfo
            {
                IsUpdateAvailable = updateAvailable,
                CurrentVersion = currentVersion.ToString(),
                LatestVersion = cleanVersion,
                DownloadUrl = downloadUrl,
                Changelog = root.GetProperty(JsonPropertyBody).GetString() ?? string.Empty,
                PublishedAt = root.GetProperty(JsonPropertyPublishedAt).GetDateTime()
            };
        }
        catch (Exception exception)
        {
            LogUpdateResponseParsingFailed(_logger, exception);

            return new UpdateInfo { CheckFailed = true, CurrentVersion = currentVersion.ToString() };
        }
    }

    public Task<UpdateInstallOutcome> DownloadAndInstallAsync(UpdateInfo updateInfo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updateInfo);

        return DownloadAndInstallCoreAsync(updateInfo, cancellationToken);
    }

    private async Task<UpdateInstallOutcome> DownloadAndInstallCoreAsync(UpdateInfo updateInfo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(updateInfo.DownloadUrl))
        {
            LogUpdateDownloadUrlMissing(_logger);
            return UpdateInstallOutcome.DownloadRejected;
        }

        if (!IsApprovedDownloadUrl(updateInfo.DownloadUrl))
        {
            return UpdateInstallOutcome.DownloadRejected;
        }

        string? stagingDirectory = null;

        try
        {
            string tempDir = _fileSystemPort.ResolveEnvironmentPath(TempEnvironmentVariable);
            string stagingFolderName = string.Format(CultureInfo.InvariantCulture, UpdateStagingFolderFormat, Guid.NewGuid().ToString("N"));
            stagingDirectory = _fileSystemPort.CombinePaths(tempDir, stagingFolderName);

            _fileSystemPort.CreateDirectory(stagingDirectory);

            string updateFileName = string.Format(CultureInfo.InvariantCulture, UpdateFileNameFormat, updateInfo.LatestVersion);
            string tempFile = _fileSystemPort.CombinePaths(stagingDirectory, updateFileName);

            await _httpDownloadPort.DownloadFileAsync(
                updateInfo.DownloadUrl,
                tempFile,
                new Progress<DownloadProgressStatus>(),
                cancellationToken,
                IsApprovedSource).ConfigureAwait(false);

            LogUpdateDownloaded(_logger, tempFile);

            int? exitCode;

            // Open from the check of the signature until Setup has ended: in between no other program can replace the
            // checked file with another one.
            using (_fileSystemPort.OpenRead(tempFile))
            {
                if (!_signatureVerifier.IsTrustedPublisher(tempFile))
                {
                    LogSignatureVerificationRejected(_logger, tempFile);

                    return UpdateInstallOutcome.DownloadRejected;
                }

                exitCode = await _processControlPort.StartExecutableAsync(tempFile).ConfigureAwait(false);
            }

            // Only a successful Setup replaces the app; after a cancelled or failed one the app stays usable.
            if (exitCode != 0)
            {
                LogInstallerNotCompleted(_logger, exitCode);

                return UpdateInstallOutcome.InstallerNotCompleted;
            }

            // Before the app ends, because the "finally" below does not run any more then.
            DeleteStagingDirectory(stagingDirectory);
            stagingDirectory = null;
            _applicationLifetimeUseCase.ExitApplication(0);

            return UpdateInstallOutcome.Installed;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(DownloadAndInstallFailedExceptionMessage, exception);
        }
        finally
        {
            if (stagingDirectory is not null)
            {
                DeleteStagingDirectory(stagingDirectory);
            }
        }
    }

    private void DeleteStagingDirectory(string stagingDirectory)
    {
        try
        {
            _fileSystemPort.DeleteDirectory(stagingDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogStagingDirectoryNotDeleted(_logger, exception, stagingDirectory);
        }
    }

    // GitHub redirects the download of a release file to its own storage; every address on the way has to be one of them.
    private static bool IsApprovedSource(Uri source)
    {
        if (!string.Equals(source.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            return false;
        }

        return Array.Exists(ApprovedDownloadHosts, approvedHost => string.Equals(source.Host, approvedHost, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsApprovedDownloadUrl(string downloadUrl)
    {
        if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out Uri? uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            LogDownloadSchemeRejected(_logger, downloadUrl);
            return false;
        }

        if (Array.Exists(ApprovedDownloadHosts, approvedHost => string.Equals(uri.Host, approvedHost, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        LogDownloadHostRejected(_logger, downloadUrl);

        return false;
    }


    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateCheckFailed,
        Level = LogLevel.Warning,
        Message = "Update check failed: {Status}")]
    private static partial void LogUpdateCheckFailed(ILogger logger, ResponseCode status);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdatePayloadTooLarge,
        Level = LogLevel.Warning,
        Message = "GitHub release payload exceeds maximum allowed size of 1 MB.")]
    private static partial void LogUpdatePayloadTooLarge(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateResponseParsingFailed,
        Level = LogLevel.Error,
        Message = "Error parsing the GitHub response.")]
    private static partial void LogUpdateResponseParsingFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateDownloadUrlMissing,
        Level = LogLevel.Error,
        Message = "No download URL found in update information.")]
    private static partial void LogUpdateDownloadUrlMissing(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateDownloaded,
        Level = LogLevel.Information,
        Message = "Update downloaded to: {Path}")]
    private static partial void LogUpdateDownloaded(ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateInstallerNotCompleted,
        Level = LogLevel.Warning,
        Message = "Setup did not complete (exit code {ExitCode}); the application stays open.")]
    private static partial void LogInstallerNotCompleted(ILogger logger, int? exitCode);

    [LoggerMessage(
        EventId = LogEventIds.Security.SignatureVerificationRejected,
        Level = LogLevel.Error,
        Message = "Update aborted: the downloaded package {Path} does not carry a valid, trusted code signature. The file was deleted and NOT executed.")]
    private static partial void LogSignatureVerificationRejected(ILogger logger, string path);

    [LoggerMessage(
        EventId = LogEventIds.Security.DownloadSchemeRejected,
        Level = LogLevel.Error,
        Message = "Refusing update download: {Url} does not use HTTPS.")]
    private static partial void LogDownloadSchemeRejected(ILogger logger, string url);

    [LoggerMessage(
        EventId = LogEventIds.Security.DownloadHostRejected,
        Level = LogLevel.Error,
        Message = "Refusing update download: {Url} does not point to an approved GitHub release host.")]
    private static partial void LogDownloadHostRejected(ILogger logger, string url);

    [LoggerMessage(
        EventId = LogEventIds.Update.UpdateStagingCleanupFailed,
        Level = LogLevel.Warning,
        Message = "The folder of the downloaded update {Path} could not be deleted.")]
    private static partial void LogStagingDirectoryNotDeleted(ILogger logger, Exception exception, string path);
}
