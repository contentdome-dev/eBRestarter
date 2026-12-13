using System.Net;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.XUnit.Test.MutationTests.Infrastructure.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Downloads are answered in-process by a stub handler and written only into a unique temporary folder.
/// The progress throttle runs on a fake clock that the response stream advances while it is read.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterHttpClientDownloadHandlerMutationTests : IDisposable
{
    private const int ChunkSize = 1000;
    private const string DefaultUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/144.0.0.0 Safari/537.36";
    private const long MaximumDownloadSize = 512L * 1024 * 1024;
    private const string Url = "https://downloads.test.invalid/setup.exe";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"eB_Mutation_Download_{Guid.NewGuid():N}");
    private readonly string _destination;
    private readonly List<DownloadProgressStatus> _reports = [];
    private readonly FakeTimeProvider _time = new();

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
        using HttpClient httpClient = new();

        _ = new AdapterHttpClientDownloadHandler(httpClient, _time);

        httpClient.DefaultRequestHeaders.UserAgent.ToString().ShouldBe(DefaultUserAgent);
    }

    [Fact]
    public void Constructor_ShouldKeepTheUserAgentOfTheClient()
    {
        using HttpClient httpClient = new();
        httpClient.DefaultRequestHeaders.Add("User-Agent", "custom/1.0");

        _ = new AdapterHttpClientDownloadHandler(httpClient, _time);

        httpClient.DefaultRequestHeaders.UserAgent.ToString().ShouldBe("custom/1.0");
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldSendTheDefaultUserAgent_WhenTheFactoryClientHasNone()
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        using HttpClient httpClient = new(handler);
        AdapterHttpClientDownloadHandler sut = new(FactoryFor(httpClient), _time);

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_ => { }), TestContext.Current.CancellationToken);

        handler.Requests.ShouldHaveSingleItem().Headers.UserAgent.ToString().ShouldBe(DefaultUserAgent);
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldKeepTheUserAgentOfTheFactoryClient()
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        using HttpClient httpClient = new(handler);
        httpClient.DefaultRequestHeaders.Add("User-Agent", "custom/1.0");
        AdapterHttpClientDownloadHandler sut = new(FactoryFor(httpClient), _time);

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_ => { }), TestContext.Current.CancellationToken);

        handler.Requests.ShouldHaveSingleItem().Headers.UserAgent.ToString().ShouldBe("custom/1.0");
    }

    [Fact]
    public void DownloadFileAsync_ShouldThrowArgumentNullException_WhenTheUrlIsNull()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload"));

        Should.Throw<ArgumentNullException>(() => sut.DownloadFileAsync(null!, _destination, null!, CancellationToken.None));
    }

    [Fact]
    public void DownloadFileAsync_ShouldThrowArgumentNullException_WhenTheDestinationIsNull()
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        AdapterHttpClientDownloadHandler sut = CreateSut(handler);

        Should.Throw<ArgumentNullException>(() => sut.DownloadFileAsync(Url, null!, null!, CancellationToken.None));
        handler.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("http://downloads.test.invalid/setup.exe")]
    [InlineData("ftp://downloads.test.invalid/setup.exe")]
    [InlineData("downloads.test.invalid/setup.exe")]
    public void DownloadFileAsync_ShouldRejectEverythingButAbsoluteHttpsUrls(string url)
    {
        RecordingHttpMessageHandler handler = RecordingHttpMessageHandler.Returning(HttpStatusCode.OK, "payload");
        AdapterHttpClientDownloadHandler sut = CreateSut(handler);

        ArgumentException exception = Should.Throw<ArgumentException>(() => sut.DownloadFileAsync(url, _destination, null!, CancellationToken.None));

        exception.ParamName.ShouldBe("url");
        exception.Message.ShouldContain(url);
        handler.Requests.ShouldBeEmpty();
        File.Exists(_destination).ShouldBeFalse();
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldAcceptADownload_WhenItAnnouncesExactlyTheMaximumSize()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(AnnouncingLength(MaximumDownloadSize));

        await sut.DownloadFileAsync(Url, _destination, null!, TestContext.Current.CancellationToken);

        File.ReadAllText(_destination).ShouldBe("payload");
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldAbort_WhenTheDownloadAnnouncesMoreThanTheMaximumSize()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(AnnouncingLength(MaximumDownloadSize + 1));

        await Should.ThrowAsync<InvalidOperationException>(() => sut.DownloadFileAsync(Url, _destination, null!, TestContext.Current.CancellationToken));
        File.Exists(_destination).ShouldBeFalse();
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldReportProgress_OnlyAfterMoreThan100Milliseconds_AndAtTheEnd()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(TimedChunks(announceLength: true, 100, 100, 100, 100, 100));

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_reports.Add), TestContext.Current.CancellationToken);

        _reports.Select(report => report.BytesReceived).ShouldBe(new long[] { 2000, 4000, 5000 });
        _reports.Select(report => report.TotalBytes).ShouldAllBe(total => total == 5000);
        _reports.Select(report => report.Percentage).ShouldBe(new[] { 40.0, 80.0, 100.0 }, 1e-9);
        new FileInfo(_destination).Length.ShouldBe(5000);
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldMeasureTheInterval_FromTheLastReport()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(TimedChunks(announceLength: true, 150, 60, 60, 60, 10));

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_reports.Add), TestContext.Current.CancellationToken);

        _reports.Select(report => report.BytesReceived).ShouldBe(new long[] { 1000, 3000, 5000 });
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldReportOnlyTheEnd_WhenTheDownloadIsFasterThan100Milliseconds()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(TimedChunks(announceLength: true, 20, 20, 20, 20, 20));

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_reports.Add), TestContext.Current.CancellationToken);

        _reports.ShouldHaveSingleItem().ShouldBe(new DownloadProgressStatus(5000, 5000, 100.0));
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldNotReportProgress_WhenTheSizeIsUnknown()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(TimedChunks(announceLength: false, 150, 150, 150));

        await sut.DownloadFileAsync(Url, _destination, new SynchronousProgress<DownloadProgressStatus>(_reports.Add), TestContext.Current.CancellationToken);

        _reports.ShouldBeEmpty();
        new FileInfo(_destination).Length.ShouldBe(3000);
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldDownloadWithoutProgress_WhenNoProgressIsGiven()
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(TimedChunks(announceLength: true, 150, 150, 150));

        await sut.DownloadFileAsync(Url, _destination, null!, TestContext.Current.CancellationToken);

        new FileInfo(_destination).Length.ShouldBe(3000);
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldGiveUp_WhenTheServerSendsNoDataForAMinute()
    {
        StallingStream stream = new();
        AdapterHttpClientDownloadHandler sut = CreateSut(new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) }));

        Task download = sut.DownloadFileAsync(Url, _destination, null!, TestContext.Current.CancellationToken);
        await stream.ReadStarted.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        _time.Advance(TimeSpan.FromSeconds(59));
        download.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));

        TimeoutException exception = await Should.ThrowAsync<TimeoutException>(() => download);

        exception.Message.ShouldContain("60 seconds");
    }

    [Theory]
    [InlineData("https://downloads.test.invalid/redirected.exe", true)]
    [InlineData("https://other.test.invalid/redirected.exe", false)]
    public async Task DownloadFileAsync_ShouldCheckTheAddressTheFileFinallyComesFrom(string finalAddress, bool allowed)
    {
        AdapterHttpClientDownloadHandler sut = CreateSut(new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("payload"),
            RequestMessage = new HttpRequestMessage(HttpMethod.Get, finalAddress),
        }));

        Task download = sut.DownloadFileAsync(Url, _destination, null!, TestContext.Current.CancellationToken, source => source.Host == "downloads.test.invalid");

        if (allowed)
        {
            await download;
            File.ReadAllText(_destination).ShouldBe("payload");
        }
        else
        {
            InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(() => download);
            exception.Message.ShouldContain(finalAddress);
            File.Exists(_destination).ShouldBeFalse();
        }
    }

    private static RecordingHttpMessageHandler AnnouncingLength(long announcedLength)
    {
        return new(_ =>
        {
            ByteArrayContent content = new("payload"u8.ToArray());
            content.Headers.ContentLength = announcedLength;

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
    }

    private AdapterHttpClientDownloadHandler CreateSut(HttpMessageHandler handler) => new(new HttpClient(handler), _time);

    private static IHttpClientFactory FactoryFor(HttpClient httpClient)
    {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(AdapterHttpClientDownloadHandler.HttpClientName).Returns(httpClient);

        return factory;
    }

    private RecordingHttpMessageHandler TimedChunks(bool announceLength, params int[] millisecondsPerChunk)
    {
        return new(_ =>
        {
            StreamContent content = new(new ClockAdvancingStream(_time, millisecondsPerChunk));
            if (announceLength)
            {
                content.Headers.ContentLength = millisecondsPerChunk.Length * ChunkSize;
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
    }

    /// <summary>A response whose first read never returns, like a connection that stalls without being closed.</summary>
    private sealed class StallingStream : Stream
    {
        private readonly TaskCompletionSource _readStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task ReadStarted => _readStarted.Task;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _readStarted.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override void Flush()
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Returns one chunk of <see cref="ChunkSize"/> bytes per read and advances the fake clock by the time the chunk took.
    /// </summary>
    private sealed class ClockAdvancingStream : Stream
    {
        private readonly FakeTimeProvider _time;
        private readonly int[] _millisecondsPerChunk;
        private int _nextChunk;

        public ClockAdvancingStream(FakeTimeProvider time, int[] millisecondsPerChunk)
        {
            _time = time;
            _millisecondsPerChunk = millisecondsPerChunk;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_nextChunk == _millisecondsPerChunk.Length)
            {
                return 0;
            }

            _time.Advance(TimeSpan.FromMilliseconds(_millisecondsPerChunk[_nextChunk++]));

            int length = Math.Min(ChunkSize, buffer.Length);
            buffer[..length].Fill(0x2A);

            return length;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer, offset, count));

        public override void Flush()
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
