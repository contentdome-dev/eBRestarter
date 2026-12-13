using System;
using System.Buffers;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterHttpClientDownloadHandler : IOutboundPortHttpDownload
{
    private const int BufferSizeBytes = 8192;
    private const string DefaultUserAgentHeaderValue = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/144.0.0.0 Safari/537.36";
    private const double PercentageMultiplier = 100.0;
    private const long UnknownContentLength = -1L;
    private const string UserAgentHeaderName = "User-Agent";

    private const string InsecureSchemeExceptionMessage = "Only HTTPS downloads are permitted. Rejected URL scheme: ";

    private const long MaximumDownloadSizeBytes = 512L * 1024 * 1024;

    private const string SizeLimitExceededExceptionMessage = "The download exceeds the permitted maximum size of 512 MB and was aborted.";
    private const string SourceRejectedExceptionMessage = "The download was redirected to an address that is not allowed: ";
    private const string StalledExceptionMessage = "The download stalled: the server sent no data for 60 seconds.";

    public const string HttpClientName = "eBRestarter.DownloadHandler";

    private static readonly TimeSpan ProgressReportInterval = TimeSpan.FromMilliseconds(100);

    // HttpClient.Timeout ends once the headers arrived; without a limit per read, a connection that stalls without being
    // closed would keep the download (and the update button) waiting forever.
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(60);

    private readonly HttpClient? _httpClient;
    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly TimeProvider _timeProvider;


    [ActivatorUtilitiesConstructor]
    public AdapterHttpClientDownloadHandler(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
    }

    public AdapterHttpClientDownloadHandler(HttpClient httpClient, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _timeProvider = timeProvider;

        if (!_httpClient.DefaultRequestHeaders.Contains(UserAgentHeaderName))
        {
            _httpClient.DefaultRequestHeaders.Add(UserAgentHeaderName, DefaultUserAgentHeaderValue);
        }
    }


    public Task DownloadFileAsync(
        string url,
        string destinationPath,
        IProgress<DownloadProgressStatus> progress,
        CancellationToken cancel,
        Func<Uri, bool>? isAllowedSource = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(destinationPath);

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? requestUri)
            || !string.Equals(requestUri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            throw new ArgumentException($"{InsecureSchemeExceptionMessage}{url}", nameof(url));
        }

        return DownloadFileCoreAsync(url, destinationPath, progress, isAllowedSource, cancel);
    }

    private async Task<int> ReadWithTimeoutAsync(Stream contentStream, byte[] buffer, CancellationToken cancel)
    {
        try
        {
            return await contentStream.ReadAsync(buffer.AsMemory(0, BufferSizeBytes), cancel).AsTask()
                .WaitAsync(ReadTimeout, _timeProvider, cancel).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException(StalledExceptionMessage, exception);
        }
    }

    private HttpClient CreateHttpClient()
    {
        if (_httpClient is not null)
        {
            return _httpClient;
        }

        HttpClient client = _httpClientFactory!.CreateClient(HttpClientName);
        if (!client.DefaultRequestHeaders.Contains(UserAgentHeaderName))
        {
            client.DefaultRequestHeaders.Add(UserAgentHeaderName, DefaultUserAgentHeaderValue);
        }

        return client;
    }

    private async Task DownloadFileCoreAsync(
        string url,
        string destinationPath,
        IProgress<DownloadProgressStatus> progress,
        Func<Uri, bool>? isAllowedSource,
        CancellationToken cancel)
    {
        HttpClient httpClient = CreateHttpClient();

        using HttpResponseMessage response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        // The address after all redirects: a check of the first address alone would let a redirect lead anywhere.
        Uri? source = response.RequestMessage?.RequestUri;
        if (isAllowedSource is not null && (source is null || !isAllowedSource(source)))
        {
            throw new InvalidOperationException($"{SourceRejectedExceptionMessage}{source}");
        }

        long totalBytes = response.Content.Headers.ContentLength ?? UnknownContentLength;
        bool canReportProgress = totalBytes != UnknownContentLength;

        if (totalBytes > MaximumDownloadSizeBytes)
        {
            throw new InvalidOperationException(SizeLimitExceededExceptionMessage);
        }

        Stream contentStream = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        await using (contentStream.ConfigureAwait(false))
        {
            FileStream fileStream = new(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSizeBytes, useAsync: true);
            await using (fileStream.ConfigureAwait(false))
            {
                byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSizeBytes);
                try
                {
                    long totalRead = 0;
                    int bytesRead;

                    long startTimestamp = _timeProvider.GetTimestamp();
                    TimeSpan lastUpdate = TimeSpan.Zero;

                    while ((bytesRead = await ReadWithTimeoutAsync(contentStream, buffer, cancel).ConfigureAwait(false)) > 0)
                    {
                        totalRead += bytesRead;

                        if (totalRead > MaximumDownloadSizeBytes)
                        {
                            throw new InvalidOperationException(SizeLimitExceededExceptionMessage);
                        }

                        await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancel).ConfigureAwait(false);

                        if (canReportProgress && progress is not null)
                        {
                            TimeSpan elapsed = _timeProvider.GetElapsedTime(startTimestamp);

                            if (elapsed - lastUpdate > ProgressReportInterval || totalRead == totalBytes)
                            {
                                lastUpdate = elapsed;

                                double percentage = (double)totalRead / totalBytes * PercentageMultiplier;

                                progress.Report(new DownloadProgressStatus(totalRead, totalBytes, percentage));
                            }
                        }
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }
            }
        }
    }
}
