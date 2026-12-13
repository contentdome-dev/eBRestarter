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
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Cleanup;

/// <summary>
/// Browser and file deletion are substitutes, so no browser is closed and no file is deleted.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class DeleteBrowserContentUseCaseMutationTests
{
    private const string CacheDirectory = @"C:\Profile\Cache";
    private const string CookiesDirectory = @"C:\Profile\Cookies";
    private const string CookieFile = @"C:\Profile\cookies.sqlite";

    private readonly IOutboundPortBrowser _browser = Substitute.For<IOutboundPortBrowser>();
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly IOutboundPortFileDeletion _fileDeletion = Substitute.For<IOutboundPortFileDeletion>();
    private readonly IOutboundPortApplicationValidator<DeleteBrowserContentRequest> _validator =
        Substitute.For<IOutboundPortApplicationValidator<DeleteBrowserContentRequest>>();
    private readonly List<DeleteBrowserContentProgress> _updates = [];
    private readonly DeleteBrowserContentUseCase _sut;

    public DeleteBrowserContentUseCaseMutationTests()
    {
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(_browser);
        _browser.ResolvePaths().Returns(new BrowserPaths([CacheDirectory], [CookiesDirectory], []) { CookieFiles = [CookieFile] });
        _validator.Validate(Arg.Any<DeleteBrowserContentRequest>()).Returns(ValidationResult.Success());

        _sut = new DeleteBrowserContentUseCase(
            _browserFactory,
            _fileDeletion,
            _validator,
            NullLogger<DeleteBrowserContentUseCase>.Instance);
    }

    private static DeleteBrowserContentRequest Request(bool cookies, bool cache) =>
        new(BrowserType.Chrome, DeleteCookies: cookies, DeleteCache: cache, ForceCloseProcess: false);

    private Task<DeleteBrowserContentResult> ExecuteAsync(DeleteBrowserContentRequest request, CancellationToken cancellationToken = default) =>
        _sut.ExecuteAsync(request, new SynchronousProgress<DeleteBrowserContentProgress>(_updates.Add), cancellationToken);

    [Fact]
    public void ExecuteAsync_ShouldThrowImmediately_WhenTheRequestIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => _sut.ExecuteAsync(null!, new SynchronousProgress<DeleteBrowserContentProgress>(_updates.Add), CancellationToken.None));

        _browserFactory.DidNotReceive().Create(Arg.Any<BrowserType>());
    }

    [Fact]
    public async Task ExecuteAsync_ShouldDeleteOnlyTheCookies_WhenTheCacheIsNotSelected()
    {
        DeleteBrowserContentResult result = await ExecuteAsync(Request(cookies: true, cache: false));

        (result is DeleteBrowserContentSuccess).ShouldBeTrue();
        await _fileDeletion.Received(1).DeleteFilesAsync(
            Arg.Is<IReadOnlyList<string>>(directories => directories.Count == 1 && directories[0] == CookiesDirectory),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>());
        _fileDeletion.Received(1).DeleteSingleFile(CookieFile);
    }

    [Theory]
    [InlineData(2, false, 3)]
    [InlineData(2, true, 2)]
    [InlineData(0, true, 0)]
    public async Task ExecuteAsync_ShouldCountWhatStayed_InTheFoldersAndTheCookieFiles(int itemsLeftInFolders, bool cookieFileDeleted, int expected)
    {
        _fileDeletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>()).Returns(itemsLeftInFolders);
        _fileDeletion.DeleteSingleFile(CookieFile).Returns(cookieFileDeleted);

        DeleteBrowserContentResult result = await ExecuteAsync(Request(cookies: true, cache: true));

        (result is DeleteBrowserContentSuccess success && success.ItemsNotDeleted == expected).ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReportAnalyzingWithTheNumberOfDirectoriesAndThenFinished()
    {
        await ExecuteAsync(Request(cookies: true, cache: true));

        _updates.ShouldBe(
        [
            new DeleteBrowserContentProgress(CleanupStage.Analyzing, 0, 2),
            new DeleteBrowserContentProgress(CleanupStage.Finished, 2, 2),
        ]);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldPassOnEveryDeletedDirectory_BeforeFinished()
    {
        _fileDeletion
            .When(deletion => deletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>()))
            .Do(call =>
            {
                IProgress<int> directoryProgress = call.Arg<IProgress<int>>();
                directoryProgress.Report(1);
                directoryProgress.Report(2);
            });
        SynchronizationContext? previousContext = SynchronizationContext.Current;
        Task<DeleteBrowserContentResult> cleanup;

        SynchronizationContext.SetSynchronizationContext(new BusySynchronizationContext());
        try
        {
            cleanup = ExecuteAsync(Request(cookies: true, cache: true));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        await cleanup;

        _updates.ShouldBe(
        [
            new DeleteBrowserContentProgress(CleanupStage.Analyzing, 0, 2),
            new DeleteBrowserContentProgress(CleanupStage.Deleting, 1, 2),
            new DeleteBrowserContentProgress(CleanupStage.Deleting, 2, 2),
            new DeleteBrowserContentProgress(CleanupStage.Finished, 2, 2),
        ]);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldStopAfterTheDirectories_WhenCancelledMeanwhile()
    {
        using CancellationTokenSource cancellation = new();
        _fileDeletion
            .When(deletion => deletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>()))
            .Do(_ => cancellation.Cancel());

        await Should.ThrowAsync<OperationCanceledException>(() => ExecuteAsync(Request(cookies: true, cache: true), cancellation.Token));

        _fileDeletion.DidNotReceive().DeleteSingleFile(Arg.Any<string>());
        _updates.ShouldNotContain(update => update.Stage == CleanupStage.Finished);
    }

    /// <summary>
    /// Stands in for a busy UI thread: callbacks posted to it do not run during the test, so a report that is
    /// posted instead of passed on directly never arrives.
    /// </summary>
    private sealed class BusySynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }
}
