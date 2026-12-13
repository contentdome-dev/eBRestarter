using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Application.Update.Ports.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Update.BehavioralComponents.Extensions;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.Json;

namespace eBRestarter.Infrastructure.Update.Adapters.Outbound;

public sealed class AdapterGitHubUpdateService : IOutboundPortUpdate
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
            Url = GitHubApiUrl
        };

        ApiResponse response = await _restClientUseCase.ExecuteGetAsync(request, cancellationToken).ConfigureAwait(false);

        // GitHub answers 404 as long as the repository has no release: then there is simply no update.
        if (response.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return new UpdateInfo { IsUpdateAvailable = false, CurrentVersion = currentVersion.ToString() };
        }

        if (response.IsSuccess is false || string.IsNullOrEmpty(response.Content))
        {
            _logger.LogUpdateCheckFailed(response.ErrorKind, response.HttpStatusCode);

            return new UpdateInfo { CheckFailed = true, CurrentVersion = currentVersion.ToString() };
        }

        if (response.Content.Length > MaximumUpdateJsonCharacterCount)
        {
            _logger.LogUpdatePayloadTooLarge();

            return new UpdateInfo { CheckFailed = true, CurrentVersion = currentVersion.ToString() };
        }

        try
        {
            using JsonDocument releaseDocument = JsonDocument.Parse(response.Content, StrictDocumentOptions);

            JsonElement root = releaseDocument.RootElement;

            string tagName = root.GetProperty(JsonPropertyTagName).GetString() ?? DefaultZeroVersionString;

            string cleanVersion = tagName.TrimStart(VersionTagPrefix);

            if (Version.TryParse(cleanVersion, out Version? latestVersion) is false)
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
            _logger.LogUpdateResponseParsingFailed(exception);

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
            _logger.LogUpdateDownloadUrlMissing();

            return UpdateInstallOutcome.DownloadRejected;
        }

        if (IsApprovedDownloadUrl(updateInfo.DownloadUrl) is false)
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

            _logger.LogUpdateDownloaded(tempFile);

            int? exitCode;

            // Open from the check of the signature until Setup has ended: in between no other program can replace the
            // checked file with another one.
            using (_fileSystemPort.OpenRead(tempFile))
            {
                if (_signatureVerifier.IsTrustedPublisher(tempFile) is false)
                {
                    _logger.LogSignatureVerificationRejected(tempFile);

                    return UpdateInstallOutcome.DownloadRejected;
                }

                exitCode = await _processControlPort.StartExecutableAsync(tempFile).ConfigureAwait(false);
            }

            // Only a successful Setup replaces the app; after a cancelled or failed one the app stays usable.
            if (exitCode != 0)
            {
                _logger.LogInstallerNotCompleted(exitCode);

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
            _logger.LogStagingDirectoryNotDeleted(exception, stagingDirectory);
        }
    }

    // GitHub redirects the download of a release file to its own storage; every address on the way has to be one of them.
    private static bool IsApprovedSource(Uri source)
    {
        if (string.Equals(source.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) is false)
        {
            return false;
        }

        return IsApprovedHost(source);
    }

    private bool IsApprovedDownloadUrl(string downloadUrl)
    {
        if (TryCreateHttpsUri(downloadUrl, out Uri? uri) is false)
        {
            _logger.LogDownloadSchemeRejected(downloadUrl);

            return false;
        }

        if (IsApprovedHost(uri) is false)
        {
            _logger.LogDownloadHostRejected(downloadUrl);

            return false;
        }

        return true;
    }

    private static bool TryCreateHttpsUri(string url, [NotNullWhen(true)] out Uri? uri)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out uri) is false)
        {
            return false;
        }

        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal);
    }

    private static bool IsApprovedHost(Uri uri)
    {
        return Array.Exists(ApprovedDownloadHosts, approvedHost => string.Equals(uri.Host, approvedHost, StringComparison.OrdinalIgnoreCase));
    }
}
