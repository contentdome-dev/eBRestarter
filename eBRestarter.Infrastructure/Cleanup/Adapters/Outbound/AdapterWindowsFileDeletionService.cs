using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using eBRestarter.Application.Cleanup.Ports.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Cleanup.Adapters.Outbound;

public sealed partial class AdapterWindowsFileDeletionService : IOutboundPortFileDeletion
{
    private const string AllFilesSearchPattern = "*";
    private const string ProtectedFirefoxExtensionFilter = "moz-extension";

    // One level at a time, so that a folder that cannot be read only skips itself. Junctions and symbolic links are
    // skipped: following one could reach and delete files outside the folder.
    private static readonly EnumerationOptions SingleLevelOptions = new()
    {
        RecurseSubdirectories = false,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
    };

    private readonly ILogger<AdapterWindowsFileDeletionService> _logger;
    private readonly IOutboundPortOsAppPathProvider _pathProvider;


    public AdapterWindowsFileDeletionService(ILogger<AdapterWindowsFileDeletionService> logger, IOutboundPortOsAppPathProvider pathProvider)
    {
        _logger = logger;
        _pathProvider = pathProvider;
    }


    public Task<int> DeleteFilesAsync(IReadOnlyList<string> directories, IProgress<int> completedDirectoriesReporter, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(directories);
        ArgumentNullException.ThrowIfNull(completedDirectoriesReporter);

        return Task.Run(() =>
        {
            int completedDirectories = 0;
            int filesNotDeleted = 0;

            foreach (string dir in directories)
            {
                if (token.IsCancellationRequested)
                {
                    return filesNotDeleted;
                }

                filesNotDeleted += ProcessDirectory(dir, token);

                completedDirectories++;
                completedDirectoriesReporter.Report(completedDirectories);
            }

            completedDirectoriesReporter.Report(directories.Count);

            return filesNotDeleted;
        }, token);
    }

    public bool DeleteSingleFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
        {
            return true;
        }

        try
        {
            File.Delete(filePath);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogSingleFileDeletionFailed(_logger, exception, filePath);
            return false;
        }
    }

    /// <summary>
    /// Recursively deletes the contents of <paramref name="root"/> while skipping reparse points that lead outside it.
    /// </summary>
    /// <returns>The number of files and folders whose content could not be deleted.</returns>
    private int ProcessDirectory(string root, CancellationToken token)
    {
        if (!Directory.Exists(root))
        {
            return 0;
        }

        if (LeadsOutOfItsFolder(root))
        {
            LogReparsePointSkipped(_logger, root);

            return 0;
        }

        int notDeleted = 0;
        Stack<string> pending = new();
        pending.Push(root);

        while (pending.Count > 0)
        {
            string folder = pending.Pop();

            // A folder that cannot be listed counts once; it yields no files and no subfolders.
            if (!TryListFolder(folder, out string[] files, out string[] subfolders))
            {
                notDeleted++;
            }

            foreach (string file in files)
            {
                if (token.IsCancellationRequested)
                {
                    return notDeleted;
                }

                if (!TryDeleteFile(file))
                {
                    notDeleted++;
                }
            }

            foreach (string subfolder in subfolders)
            {
                pending.Push(subfolder);
            }
        }

        if (notDeleted > 0)
        {
            LogFilesNotDeleted(_logger, notDeleted, root);
        }

        try
        {
            Directory.Delete(root, recursive: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogDirectoryNotRemoved(_logger, exception, root);
        }

        return notDeleted;
    }

    private bool TryListFolder(string folder, out string[] files, out string[] subfolders)
    {
        try
        {
            files = Directory.GetFiles(folder, AllFilesSearchPattern, SingleLevelOptions);
            subfolders = Directory.GetDirectories(folder, AllFilesSearchPattern, SingleLevelOptions);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogDirectoryEnumerationFailed(_logger, exception, folder);
            files = [];
            subfolders = [];

            return false;
        }
    }

    // A link in the folder itself, or in a folder between it and eBRestarter's own data folder, would lead the cleanup
    // elsewhere. Folders outside eBRestarter's data folder are only checked themselves.
    private bool LeadsOutOfItsFolder(string directory)
    {
        if (IsReparsePoint(directory))
        {
            return true;
        }

        string appDataPath = _pathProvider.RetrieveAppDataPath();

        if (string.IsNullOrWhiteSpace(appDataPath))
        {
            return false;
        }

        string ownRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(appDataPath));

        for (string? parent = Path.GetDirectoryName(Path.GetFullPath(directory)); parent is not null && IsBelow(parent, ownRoot); parent = Path.GetDirectoryName(parent))
        {
            if (IsReparsePoint(parent))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBelow(string path, string root)
    {
        return path.Length > root.Length
            && path.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            && path[root.Length] is '\\' or '/';
    }

    private bool IsReparsePoint(string path)
    {
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogReparsePointCheckFailed(_logger, exception, path);
            return true;
        }
    }

    private bool TryDeleteFile(string file)
    {
        if (file.Contains(ProtectedFirefoxExtensionFilter, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            File.Delete(file);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogFileDeletionFailed(_logger, exception, file);
            return false;
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheDirectoryUnreadable,
        Level = LogLevel.Debug,
        Message = "Error while gathering files from directory: {Directory}")]
    private static partial void LogDirectoryEnumerationFailed(
        ILogger logger,
        Exception exception,
        string directory);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheDirectoryNotRemoved,
        Level = LogLevel.Debug,
        Message = "Directory could not be deleted (it might not be empty): {Directory}")]
    private static partial void LogDirectoryNotRemoved(
        ILogger logger,
        Exception exception,
        string directory);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheFileDeletionFailed,
        Level = LogLevel.Debug,
        Message = "Error while deleting file payload: {File}")]
    private static partial void LogFileDeletionFailed(
        ILogger logger,
        Exception exception,
        string file);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheSingleFileDeletionFailed,
        Level = LogLevel.Warning,
        Message = "Error while deleting individual file: {File}")]
    private static partial void LogSingleFileDeletionFailed(
        ILogger logger,
        Exception exception,
        string file);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheReparsePointSkipped,
        Level = LogLevel.Debug,
        Message = "Skipping reparse point (junction/symlink) {Directory} during cleanup to avoid deleting outside the cleanup root.")]
    private static partial void LogReparsePointSkipped(
        ILogger logger,
        string directory);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheReparsePointEvaluationFailed,
        Level = LogLevel.Warning,
        Message = "Error while evaluating reparse point attributes for {Path}. Treating path as reparse point to prevent traversal outside cleanup root.")]
    private static partial void LogReparsePointCheckFailed(
        ILogger logger,
        Exception exception,
        string path);

    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserCacheFilesNotDeleted,
        Level = LogLevel.Warning,
        Message = "{Count} files or folders in {Directory} could not be deleted; they may be in use or protected.")]
    private static partial void LogFilesNotDeleted(
        ILogger logger,
        int count,
        string directory);
}
