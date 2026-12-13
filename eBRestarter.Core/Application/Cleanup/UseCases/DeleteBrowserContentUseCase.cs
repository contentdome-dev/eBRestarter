using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.ObjectArchetypes.Enums;
using eBRestarter.Application.Cleanup.Ports.Outbound;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;

namespace eBRestarter.Application.Cleanup.UseCases;

/// <summary>
/// Deletes cache and/or cookies of the dedicated eBRestarter browser profile.
/// </summary>
public sealed partial class DeleteBrowserContentUseCase
{
    private readonly IOutboundPortBrowserFactory _browserFactory;
    private readonly IOutboundPortFileDeletion _fileDeletionService;
    private readonly IOutboundPortApplicationValidator<DeleteBrowserContentRequest> _validator;
    private readonly ILogger<DeleteBrowserContentUseCase> _logger;

    public DeleteBrowserContentUseCase(
        IOutboundPortBrowserFactory browserFactory,
        IOutboundPortFileDeletion fileDeletionService,
        IOutboundPortApplicationValidator<DeleteBrowserContentRequest> validator,
        ILogger<DeleteBrowserContentUseCase> logger)
    {
        _browserFactory = browserFactory;
        _fileDeletionService = fileDeletionService;
        _validator = validator;
        _logger = logger;
    }

    /// <summary>
    /// Deletes the requested browser profile content and reports progress.
    /// </summary>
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
        ValidationResult validationResult = _validator.Validate(request);
        if (!validationResult.IsValid)
        {
            LogCleanupRequestRejected(_logger, validationResult.Errors[0].ErrorMessage);
            return new DeleteBrowserContentFailure(CleanupFailureReason.InvalidRequest);
        }

        try
        {
            IOutboundPortBrowser browser = _browserFactory.Create(request.BrowserType);

            if (request.ForceCloseProcess)
            {
                progress.Report(new DeleteBrowserContentProgress(CleanupStage.ClosingBrowser, 0, 0));
                await browser.CloseAsync(cancellationToken).ConfigureAwait(false);
            }

            if (browser.IsRunning)
            {
                return new DeleteBrowserContentProcessConflict();
            }

            BrowserPaths browserPaths = browser.ResolvePaths();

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
            // Passed on directly: Progress<T> would post the reports to the thread pool, so a "deleting" report could
            // arrive after "finished".
            IProgress<int> directoryProgress = progress.Convert<int, DeleteBrowserContentProgress>(completed =>
                new DeleteBrowserContentProgress(CleanupStage.Deleting, completed, totalSteps));

            int itemsNotDeleted = await _fileDeletionService.DeleteFilesAsync(directoriesToDelete, directoryProgress, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (request.DeleteCookies)
            {
                foreach (string cookieFile in browserPaths.CookieFiles)
                {
                    bool deleted = _fileDeletionService.DeleteSingleFile(cookieFile);
                    if (!deleted)
                    {
                        itemsNotDeleted++;
                    }
                }
            }

            progress.Report(new DeleteBrowserContentProgress(CleanupStage.Finished, totalSteps, totalSteps));

            return new DeleteBrowserContentSuccess(itemsNotDeleted);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogUnexpectedCleanupError(_logger, exception, request.BrowserType);

            return new DeleteBrowserContentFailure(CleanupFailureReason.Unexpected);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCleanupRequestRejected,
        Level = LogLevel.Warning,
        Message = "Browser cleanup request rejected: {Reason}")]
    private static partial void LogCleanupRequestRejected(ILogger logger, string reason);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCleanupFailed,
        Level = LogLevel.Error,
        Message = "Unexpected error deleting browser content for browser {BrowserType}.")]
    private static partial void LogUnexpectedCleanupError(ILogger logger, Exception exception, BrowserType browserType);
}
