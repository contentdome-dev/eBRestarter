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

    // Junctions and symbolic links are skipped: following one could reach and delete files outside the folder.
    private static readonly EnumerationOptions FilesBelowFolderOptions = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
    };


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
            int completedDirectories = InitialCounterValue;

            foreach (var dir in directories)
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                ProcessDirectory(dir, token, _logger);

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

    private static void ProcessDirectory(string dir, CancellationToken token, ILogger logger)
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

        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(dir, AllFilesSearchPattern, FilesBelowFolderOptions);
        }
        catch (Exception exception)
        {
            logger.LogDirectoryEnumerationFailed(exception, dir);

            return;
        }

        foreach (var file in files)
        {
            if (token.IsCancellationRequested)
            {
                return;
            }

            ProcessFile(file, logger);
        }

        if (token.IsCancellationRequested)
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

    private static void ProcessFile(string file, ILogger logger)
    {
        try
        {
            if (file.Contains(ProtectedFirefoxExtensionFilter, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            File.Delete(file);
        }
        catch (Exception exception)
        {
            logger.LogFileDeletionFailed(exception, file);
        }
    }
}