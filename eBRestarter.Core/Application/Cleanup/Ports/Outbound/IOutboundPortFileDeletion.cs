namespace eBRestarter.Application.Cleanup.Ports.Outbound;

public interface IOutboundPortFileDeletion
{
    /// <summary>
    /// Deletes the contents of <paramref name="directories"/> and reports the number of finished directories.
    /// </summary>
    /// <returns>The number of files and folders that could not be deleted, for example because they are in use.</returns>
    Task<int> DeleteFilesAsync(
        IReadOnlyList<string> directories,
        IProgress<int> completedDirectoriesReporter,
        CancellationToken token);

    /// <summary>
    /// Deletes a single file if it exists.
    /// </summary>
    /// <returns><see langword="false"/> if the file exists but could not be deleted.</returns>
    bool DeleteSingleFile(string filePath);
}
