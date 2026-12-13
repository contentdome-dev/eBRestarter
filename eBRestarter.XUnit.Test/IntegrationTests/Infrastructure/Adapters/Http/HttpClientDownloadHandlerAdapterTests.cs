using NSubstitute;
using Shouldly;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.IntegrationTests.Infrastructure.Adapters.Http
{
    [Trait("Category", "Integration")]
    public class HttpClientDownloadHandlerAdapterTests : IDisposable
    {
        private const int RandomSeed = 20260811;

        private readonly string _tempFilePath;

        public HttpClientDownloadHandlerAdapterTests()
        {
            _tempFilePath = Path.Combine(Path.GetTempPath(), $"download_test_{Guid.NewGuid()}.exe");
        }

        public void Dispose()
        {
            if (File.Exists(_tempFilePath))
            {
                File.Delete(_tempFilePath);
            }

            GC.SuppressFinalize(this);
        }

        [Fact]
        public async Task DownloadFileAsync_ServerReturnsContent_WritesExactBytesToDisk()
        {
            byte[] contentBytes = Encoding.UTF8.GetBytes("Dies sind simulierte Binärdaten für den Download-Test.");
            AdapterHttpClientDownloadHandler sut = CreateSut(HttpStatusCode.OK, contentBytes);

            await sut.DownloadFileAsync("https://example.com/setup.exe", _tempFilePath, null!, TestContext.Current.CancellationToken);

            File.Exists(_tempFilePath).ShouldBeTrue();
            (await File.ReadAllBytesAsync(_tempFilePath, TestContext.Current.CancellationToken)).ShouldBe(contentBytes);
        }

        [Fact]
        public async Task DownloadFileAsync_ContentSpansMultipleChunks_ReportsProgressReaching100Percent()
        {
            const int contentSize = 10000;
            byte[] contentBytes = new byte[contentSize];
            new Random(RandomSeed).NextBytes(contentBytes);

            List<DownloadProgressStatus> progressReports = new();
            SynchronousProgress<DownloadProgressStatus> progress = new(progressReports.Add);
            AdapterHttpClientDownloadHandler sut = CreateSut(HttpStatusCode.OK, contentBytes);

            await sut.DownloadFileAsync("https://test.com", _tempFilePath, progress, TestContext.Current.CancellationToken);

            progressReports.ShouldNotBeEmpty();
            progressReports.Last().Percentage.ShouldBe(100.0);
            progressReports.Last().TotalBytes.ShouldBe(contentSize);
        }

        [Fact]
        public async Task DownloadFileAsync_ServerReturnsNotFound_ThrowsHttpRequestException()
        {
            AdapterHttpClientDownloadHandler sut = CreateSut(HttpStatusCode.NotFound, []);

            Func<Task> act = () => sut.DownloadFileAsync("https://test.com/404", _tempFilePath, null!, CancellationToken.None);

            await Should.ThrowAsync<HttpRequestException>(act);
        }

        [Fact]
        public async Task DownloadFileAsync_TokenAlreadyCancelled_ThrowsOperationCanceledException()
        {
            AdapterHttpClientDownloadHandler sut = CreateSut(HttpStatusCode.OK, new byte[1024]);
            using CancellationTokenSource cts = new();
            cts.Cancel();

            Func<Task> act = () => sut.DownloadFileAsync("https://test.com", _tempFilePath, null!, cts.Token);

            await Should.ThrowAsync<OperationCanceledException>(act);
        }

        [Fact]
        public async Task DownloadFileAsync_WithHttpClientFactory_DownloadsSuccessfully()
        {
            byte[] contentBytes = Encoding.UTF8.GetBytes("Download via IHttpClientFactory integration test payload.");
            StubHttpMessageHandler handler = new(HttpStatusCode.OK, contentBytes);
            using HttpClient httpClient = new(handler);
            IHttpClientFactory factoryMock = Substitute.For<IHttpClientFactory>();
            factoryMock.CreateClient(AdapterHttpClientDownloadHandler.HttpClientName).Returns(httpClient);

            AdapterHttpClientDownloadHandler sut = new(factoryMock, TimeProvider.System);

            await sut.DownloadFileAsync("https://example.com/payload.bin", _tempFilePath, null!, TestContext.Current.CancellationToken);

            File.Exists(_tempFilePath).ShouldBeTrue();
            (await File.ReadAllBytesAsync(_tempFilePath, TestContext.Current.CancellationToken)).ShouldBe(contentBytes);
        }

        private static AdapterHttpClientDownloadHandler CreateSut(HttpStatusCode statusCode, byte[] content)
        {
            StubHttpMessageHandler handler = new(statusCode, content);

            return new AdapterHttpClientDownloadHandler(new HttpClient(handler), TimeProvider.System);
        }

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _statusCode;
            private readonly byte[] _content;

            public StubHttpMessageHandler(HttpStatusCode statusCode, byte[] content)
            {
                _statusCode = statusCode;
                _content = content;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromResult(new HttpResponseMessage
                {
                    StatusCode = _statusCode,
                    Content = new ByteArrayContent(_content)
                });
            }
        }
    }
}
