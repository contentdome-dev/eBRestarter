using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Cleanup.Ports.Outbound;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Common.Ports.Outbound;

namespace eBRestarter.Core.Application.Cleanup.UseCases;

/// <summary>
/// Deletes cache and/or cookies of the dedicated eBRestarter browser profile.
/// </summary>
public sealed class DeleteBrowserContentUseCase(
    IOutboundPortBrowserFactory browserFactory,
    IOutboundPortFileDeletion fileDeletionService,
    IOutboundPortApplicationValidator<DeleteBrowserContentRequest> validator,
    IOutboundPortApplicationLogger<DeleteBrowserContentUseCase> logger)
{
    private readonly IOutboundPortBrowserFactory _browserFactory = browserFactory;
    private readonly IOutboundPortFileDeletion _fileDeletionService = fileDeletionService;
    private readonly IOutboundPortApplicationValidator<DeleteBrowserContentRequest> _validator = validator;
    private readonly IOutboundPortApplicationLogger<DeleteBrowserContentUseCase> _logger = logger;

    /// <exception cref="OperationCanceledException">The cleanup was cancelled through <paramref name="cancellationToken"/>.</exception>
    public Task<DeleteBrowserContentResult> ExecuteAsync(
        DeleteBrowserContentRequest request,
        IProgress<DeleteBrowserContentProgress> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);

        return ExecuteCoreAsync(request, progress, cancellationToken);
    }

    private async Task<DeleteBrowserContentResult> ExecuteCoreAsync(
        DeleteBrowserContentRequest request,
        IProgress<DeleteBrowserContentProgress> progress,
        CancellationToken cancellationToken)
    {
        var validationResult = _validator.Validate(request);
        if (!validationResult.IsValid)
        {
            _logger.LogWarning(
                LogEventIds.Browser.BrowserCleanupFailed,
                "Browser cleanup request rejected: {Reason}",
                validationResult.Errors[0].ErrorMessage);
            return new DeleteBrowserContentFailure(CleanupFailureReason.InvalidRequest);
        }

        try
        {
            var browser = _browserFactory.Create(request.BrowserType);

            if (request.ForceCloseProcess)
            {
                progress.Report(new DeleteBrowserContentProgress(CleanupStage.ClosingBrowser, 0, 0));
                await browser.CloseAsync(cancellationToken).ConfigureAwait(false);
            }

            if (browser.IsRunning)
            {
                return new DeleteBrowserContentProcessConflict();
            }

            var browserPaths = browser.ResolvePaths();

            List<string> directoriesToDelete = [];

            if (request.DeleteCache && browserPaths.CacheDirs is { Count: > 0 })
            {
                directoriesToDelete.AddRange(browserPaths.CacheDirs);
            }

            if (request.DeleteCookies && browserPaths.CookiesDirs is { Count: > 0 })
            {
                directoriesToDelete.AddRange(browserPaths.CookiesDirs);
            }

            if (directoriesToDelete.Count == 0)
            {
                return new DeleteBrowserContentFailure(CleanupFailureReason.NothingToClean);
            }

            progress.Report(new DeleteBrowserContentProgress(CleanupStage.Analyzing, 0, directoriesToDelete.Count));

            int totalSteps = directoriesToDelete.Count;
            // Forwarded synchronously: Progress<T> would post the reports to the thread pool, so a "deleting" report
            // could arrive after "finished".
            var directoryProgress = new SynchronousProgress<int>(completed =>
                progress.Report(new DeleteBrowserContentProgress(CleanupStage.Deleting, completed, totalSteps)));

            await _fileDeletionService.DeleteFilesAsync(directoriesToDelete, directoryProgress, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (request.DeleteCookies)
            {
                foreach (string cookieFile in browserPaths.CookieFiles)
                {
                    _fileDeletionService.DeleteSingleFile(cookieFile);
                }
            }

            progress.Report(new DeleteBrowserContentProgress(CleanupStage.Finished, totalSteps, totalSteps));

            return new DeleteBrowserContentSuccess();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                LogEventIds.Browser.BrowserCleanupFailed,
                exception,
                "Unexpected error deleting browser content for browser {BrowserType}.",
                request.BrowserType);

            return new DeleteBrowserContentFailure(CleanupFailureReason.Unexpected);
        }
    }

    private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
