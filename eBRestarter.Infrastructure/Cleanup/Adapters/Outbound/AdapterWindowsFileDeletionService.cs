using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using eBRestarter.Core.Application.Cleanup.Ports.Outbound;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Logging;

namespace eBRestarter.Infrastructure.Cleanup.Adapters.Outbound;

public sealed class AdapterWindowsFileDeletionService : IOutboundPortFileDeletion
{
    private const string AllFilesSearchPattern = "*";
    private const int InitialCounterValue = 0;
    private const string ProtectedFirefoxExtensionFilter = "moz-extension";


    private readonly ILogger<AdapterWindowsFileDeletionService> _logger;



    public AdapterWindowsFileDeletionService(ILogger<AdapterWindowsFileDeletionService> logger)
    {
        _logger = logger;
    }


    public Task DeleteFilesAsync(IReadOnlyList<string> directories, IProgress<int> completedDirectoriesReporter, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(directories);
        ArgumentNullException.ThrowIfNull(completedDirectoriesReporter);

        return Task.Run(() =>
        {
            var context = new DeletionContext
            {
                DeletedCount = InitialCounterValue,
                Token = token
            };

            int completedDirectories = InitialCounterValue;

            foreach (var dir in directories)
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                ProcessDirectory(dir, context, _logger);

                completedDirectories++;
                completedDirectoriesReporter.Report(completedDirectories);
            }

            completedDirectoriesReporter.Report(directories.Count);

        }, token);
    }

    public void DeleteSingleFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (File.Exists(filePath))
        {
            try
            {
                File.Delete(filePath);
            }
            catch (Exception exception)
            {
                _logger.LogSingleFileDeletionFailed(exception, filePath);
            }
        }
    }

    private static void ProcessDirectory(string dir, DeletionContext context, ILogger logger)
    {
        if (!Directory.Exists(dir))
        {
            return;
        }

        if (IsReparsePoint(dir, logger))
        {
            logger.LogReparsePointSkipped(dir);

            return;
        }

        string cleanupRoot;
        IEnumerable<string> files;

        try
        {
            cleanupRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir)) + Path.DirectorySeparatorChar;

            files = Directory.EnumerateFiles(dir, AllFilesSearchPattern, SearchOption.AllDirectories);
        }
        catch (Exception exception)
        {
            logger.LogDirectoryEnumerationFailed(exception, dir);

            return;
        }

        foreach (var file in files)
        {
            if (context.Token.IsCancellationRequested)
            {
                return;
            }

            if (!IsInsideCleanupRoot(file, cleanupRoot, logger))
            {
                continue;
            }

            ProcessFile(file, context, logger);
        }

        if (context.Token.IsCancellationRequested)
        {
            return;
        }

        try
        {
            Directory.Delete(dir, recursive: false);
        }
        catch (Exception exception)
        {
            logger.LogDirectoryNotRemoved(exception, dir);
        }
    }

    private static bool IsInsideCleanupRoot(string file, string cleanupRoot, ILogger logger)
    {
        try
        {
            var resolvedPath = Path.GetFullPath(file);

            if (resolvedPath.StartsWith(cleanupRoot, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            logger.LogPathOutsideCleanupRoot(file, cleanupRoot);
        }
        catch (Exception exception)
        {
            logger.LogPathResolutionFailed(exception, file, cleanupRoot);
        }

        return false;
    }

    private static bool IsReparsePoint(string path, ILogger logger)
    {
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception exception)
        {
            logger.LogReparsePointCheckFailed(exception, path);
            return true;
        }
    }

    private static void ProcessFile(string file, DeletionContext context, ILogger logger)
    {
        try
        {
            if (file.Contains(ProtectedFirefoxExtensionFilter, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            File.Delete(file);
            context.DeletedCount++;

        }
        catch (Exception exception)
        {
            logger.LogFileDeletionFailed(exception, file);
        }
    }


    private sealed class DeletionContext
    {
        public int DeletedCount { get; set; }
        public CancellationToken Token { get; set; }
    }
}