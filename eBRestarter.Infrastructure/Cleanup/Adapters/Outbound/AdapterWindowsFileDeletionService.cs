using eBRestarter.Application.Cleanup.Ports.Outbound;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Extensions;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Infrastructure.Cleanup.Adapters.Outbound;

public sealed class AdapterWindowsFileDeletionService : IOutboundPortFileDeletion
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

        return Task.Run(() => DeleteDirectories(directories, completedDirectoriesReporter, token), token);
    }

    public bool DeleteSingleFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (File.Exists(filePath) is false)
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
            _logger.LogSingleFileDeletionFailed(exception, filePath);
            return false;
        }
    }

    private int DeleteDirectories(IReadOnlyList<string> directories, IProgress<int> completedDirectoriesReporter, CancellationToken token)
    {
        int completedDirectories = 0;
        int filesNotDeleted = 0;

        foreach (string directory in directories)
        {
            if (token.IsCancellationRequested)
            {
                return filesNotDeleted;
            }

            filesNotDeleted += ProcessDirectory(directory, token);

            completedDirectories++;
            completedDirectoriesReporter.Report(completedDirectories);
        }

        completedDirectoriesReporter.Report(directories.Count);

        return filesNotDeleted;
    }

    /// <summary>
    /// Recursively deletes the contents of <paramref name="root"/> while skipping reparse points that lead outside it.
    /// </summary>
    /// <returns>The number of files and folders whose content could not be deleted.</returns>
    private int ProcessDirectory(string root, CancellationToken token)
    {
        if (Directory.Exists(root) is false)
        {
            return 0;
        }

        if (LeadsOutOfItsFolder(root))
        {
            _logger.LogReparsePointSkipped(root);

            return 0;
        }

        int notDeleted = 0;

        Stack<string> pending = new();

        pending.Push(root);

        while (pending.Count > 0)
        {
            string folder = pending.Pop();

            // A folder that cannot be listed counts once; it yields no files and no subfolders.
            if (TryListFolder(folder, out string[] files, out string[] subfolders) is false)
            {
                notDeleted++;
            }

            foreach (string file in files)
            {
                if (token.IsCancellationRequested)
                {
                    return notDeleted;
                }

                if (TryDeleteFile(file) is false)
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
            _logger.LogFilesNotDeleted(notDeleted, root);
        }

        try
        {
            Directory.Delete(root, recursive: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogDirectoryNotRemoved(exception, root);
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
            _logger.LogDirectoryEnumerationFailed(exception, folder);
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
            _logger.LogReparsePointCheckFailed(exception, path);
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
            _logger.LogFileDeletionFailed(exception, file);
            return false;
        }
    }
}
