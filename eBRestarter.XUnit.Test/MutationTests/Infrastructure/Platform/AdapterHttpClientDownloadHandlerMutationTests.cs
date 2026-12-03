using System.Net;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.XUnit.Test.MutationTests.Infrastructure.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Downloads are answered in-process by a stub handler and written only into a unique temporary folder.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterHttpClientDownloadHandlerMutationTests : IDisposable
{
    private const string DefaultUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/144.0.0.0 Safari/537.36";
    private const long MaximumDownloadSize = 512L * 1024 * 1024;
    private const string Url = "https://downloads.test.invalid/setup.exe";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"eB_Mutation_Download_{Guid.NewGuid():N}");
    private readonly string _destination;

    public AdapterHttpClientDownloadHandlerMutationTests()
    {
        Directory.CreateDirectory(_directory);
        _destination = Path.Combine(_directory, "setup.exe");
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Constructor_ShouldAddTheDefaultUserAgent_WhenTheClientHasNone()
    {
        using var httpClient = new HttpClient();

        _ = new AdapterHttpClientDownloadHandler(httpClient);

        httpClient.DefaultRequestHeaders.UserAgent.ToString().ShouldBe(DefaultUserAgent);
    }

    [Fact]
    public void Constructor_ShouldKeepTheUserAgentOfTheClient()
    {
        using var httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Add("User-Agent", "custom/1.0");

        _ = new AdapterHttpClientDownloadHandler(httpClient);

        httpClient.DefaultRequestHeaders.UserAgent.ToString().ShouldBe("custom/1.0");
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldSendTheDefaultUserAgent_WhenTheFactoryClientHasNone()
    {
        var handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        using var httpClient = new HttpClient(handler);
        var sut = new AdapterHttpClientDownloadHandler(FactoryFor(httpClient));

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_ => { }), TestContext.Current.CancellationToken);

        handler.Requests.ShouldHaveSingleItem().Headers.UserAgent.ToString().ShouldBe(DefaultUserAgent);
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldKeepTheUserAgentOfTheFactoryClient()
    {
        var handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        using var httpClient = new HttpClient(handler);
        httpClient.DefaultRequestHeaders.Add("User-Agent", "custom/1.0");
        var sut = new AdapterHttpClientDownloadHandler(FactoryFor(httpClient));

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_ => { }), TestContext.Current.CancellationToken);

        handler.Requests.ShouldHaveSingleItem().Headers.UserAgent.ToString().ShouldBe("custom/1.0");
    }

    [Fact]
    public void DownloadFileAsync_ShouldThrowArgumentNullException_WhenTheUrlIsNull()
    {
        var sut = CreateSut(RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload"));

        Should.Throw<ArgumentNullException>(() => sut.DownloadFileAsync(null!, _destination, null!, CancellationToken.None));
    }

    [Fact]
    public void DownloadFileAsync_ShouldThrowArgumentNullException_WhenTheDestinationIsNull()
    {
        var handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        var sut = CreateSut(handler);

        Should.Throw<ArgumentNullException>(() => sut.DownloadFileAsync(Url, null!, null!, CancellationToken.None));
        handler.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("http://downloads.test.invalid/setup.exe")]
    [InlineData("ftp://downloads.test.invalid/setup.exe")]
    [InlineData("downloads.test.invalid/setup.exe")]
    public void DownloadFileAsync_ShouldRejectEverythingButAbsoluteHttpsUrls(string url)
    {
        var handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        var sut = CreateSut(handler);

        var exception = Should.Throw<ArgumentException>(() => sut.DownloadFileAsync(url, _destination, null!, CancellationToken.None));

        exception.ParamName.ShouldBe("url");
        exception.Message.ShouldContain(url);
        handler.Requests.ShouldBeEmpty();
        File.Exists(_destination).ShouldBeFalse();
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldAcceptADownload_WhenItAnnouncesExactlyTheMaximumSize()
    {
        var sut = CreateSut(AnnouncingLength(MaximumDownloadSize));

        await sut.DownloadFileAsync(Url, _destination, null!, TestContext.Current.CancellationToken);

        File.ReadAllText(_destination).ShouldBe("payload");
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldAbort_WhenTheDownloadAnnouncesMoreThanTheMaximumSize()
    {
        var sut = CreateSut(AnnouncingLength(MaximumDownloadSize + 1));

        await Should.ThrowAsync<InvalidOperationException>(() => sut.DownloadFileAsync(Url, _destination, null!, TestContext.Current.CancellationToken));
        File.Exists(_destination).ShouldBeFalse();
    }

    private static RecordingHttpMessageHandler AnnouncingLength(long announcedLength) => new(_ =>
    {
        var content = new ByteArrayContent("payload"u8.ToArray());
        content.Headers.ContentLength = announcedLength;

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    });

    private static AdapterHttpClientDownloadHandler CreateSut(HttpMessageHandler handler) => new(new HttpClient(handler));

    private static IHttpClientFactory FactoryFor(HttpClient httpClient)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(AdapterHttpClientDownloadHandler.HttpClientName).Returns(httpClient);

        return factory;
    }
}
