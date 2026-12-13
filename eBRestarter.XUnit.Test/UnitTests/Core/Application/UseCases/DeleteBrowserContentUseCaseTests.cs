using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.ObjectArchetypes.Enums;
using eBRestarter.Application.Cleanup.Ports.Outbound;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.Common.Adapters.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.UseCases;

[Trait("Category", "Unit")]
public sealed class DeleteBrowserContentUseCaseTests
{
    private readonly IOutboundPortBrowser _browser = Substitute.For<IOutboundPortBrowser>();
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly IOutboundPortFileDeletion _fileDeletion = Substitute.For<IOutboundPortFileDeletion>();
    private readonly DeleteBrowserContentUseCase _sut;

    public DeleteBrowserContentUseCaseTests()
    {
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(_browser);
        _browser.ResolvePaths().Returns(new BrowserPaths([@"C:\Cache"], [@"C:\Cookies"], []));

        _sut = new DeleteBrowserContentUseCase(
            _browserFactory,
            _fileDeletion,
            new AdapterFluentValidationWrapper<DeleteBrowserContentRequest>(new DeleteBrowserContentValidator()),
            NullLogger<DeleteBrowserContentUseCase>.Instance);
    }

    private static DeleteBrowserContentRequest Request(bool cookies = true, bool cache = true, bool forceClose = false) =>
        new(BrowserType.Chrome, DeleteCookies: cookies, DeleteCache: cache, ForceCloseProcess: forceClose);

    private Task<DeleteBrowserContentResult> ExecuteAsync(DeleteBrowserContentRequest request, List<DeleteBrowserContentProgress>? updates = null)
    {
        return _sut.ExecuteAsync(
            request,
            new SynchronousProgress<DeleteBrowserContentProgress>(progress => updates?.Add(progress)),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldThrowArgumentNullException_WhenRequestIsNull()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.ExecuteAsync(null!, new Progress<DeleteBrowserContentProgress>(), CancellationToken.None));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldThrowArgumentNullException_WhenProgressIsNull()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.ExecuteAsync(Request(), null!, CancellationToken.None));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnInvalidRequest_WhenNothingIsSelected()
    {
        DeleteBrowserContentResult result = await ExecuteAsync(Request(cookies: false, cache: false));

        (result is DeleteBrowserContentFailure { Reason: CleanupFailureReason.InvalidRequest }).ShouldBeTrue();
        await _fileDeletion.DidNotReceiveWithAnyArgs().DeleteFilesAsync(default!, default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnNothingToClean_WhenTheProfileHasNoPaths()
    {
        _browser.ResolvePaths().Returns(new BrowserPaths([], [], []));

        DeleteBrowserContentResult result = await ExecuteAsync(Request());

        (result is DeleteBrowserContentFailure { Reason: CleanupFailureReason.NothingToClean }).ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnProcessConflict_WhenTheBrowserIsStillRunning()
    {
        _browser.IsRunning.Returns(true);

        DeleteBrowserContentResult result = await ExecuteAsync(Request());

        (result is DeleteBrowserContentProcessConflict).ShouldBeTrue();
        await _fileDeletion.DidNotReceiveWithAnyArgs().DeleteFilesAsync(default!, default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldCloseTheBrowserFirst_WhenForceCloseIsRequested()
    {
        List<DeleteBrowserContentProgress> updates = new();

        DeleteBrowserContentResult result = await ExecuteAsync(Request(forceClose: true), updates);

        await _browser.Received(1).CloseAsync(Arg.Any<CancellationToken>());
        updates[0].Stage.ShouldBe(CleanupStage.ClosingBrowser);
        (result is DeleteBrowserContentSuccess).ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldDeleteOnlyTheSelectedDirectories()
    {
        await ExecuteAsync(Request(cookies: false, cache: true));

        await _fileDeletion.Received(1).DeleteFilesAsync(
            Arg.Is<IReadOnlyList<string>>(dirs => dirs.Count == 1 && dirs[0] == @"C:\Cache"),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecuteAsync_ShouldDeleteCookieFiles_OnlyWhenCookiesAreSelected(bool cookies)
    {
        const string CookieFile = @"C:\Profile\cookies.sqlite";
        _browser.ResolvePaths().Returns(new BrowserPaths([@"C:\Cache"], [@"C:\Cookies"], []) { CookieFiles = [CookieFile] });

        await ExecuteAsync(Request(cookies: cookies, cache: true));

        _fileDeletion.Received(cookies ? 1 : 0).DeleteSingleFile(CookieFile);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReportFinished_AfterAllDirectories()
    {
        List<DeleteBrowserContentProgress> updates = new();

        await ExecuteAsync(Request(), updates);

        updates[^1].ShouldBe(new DeleteBrowserContentProgress(CleanupStage.Finished, 2, 2));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnUnexpectedFailure_WhenDeletionThrows()
    {
        _fileDeletion
            .DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new IOException("locked")));

        DeleteBrowserContentResult result = await ExecuteAsync(Request());

        (result is DeleteBrowserContentFailure { Reason: CleanupFailureReason.Unexpected }).ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldPropagateCancellation()
    {
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();
        _fileDeletion
            .DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled<int>(cts.Token));

        await Should.ThrowAsync<OperationCanceledException>(() =>
            _sut.ExecuteAsync(Request(), new Progress<DeleteBrowserContentProgress>(), cts.Token));
    }
}
