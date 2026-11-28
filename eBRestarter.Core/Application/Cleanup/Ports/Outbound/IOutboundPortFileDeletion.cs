namespace eBRestarter.Core.Application.Cleanup.Ports.Outbound;

public interface IOutboundPortFileDeletion
{
    /// <summary>
    /// Deletes the contents of <paramref name="directories"/> and reports the number of finished directories.
    /// </summary>
    Task DeleteFilesAsync(
        IReadOnlyList<string> directories,
        IProgress<int> completedDirectoriesReporter,
        CancellationToken token);

    void DeleteSingleFile(string filePath);
}
