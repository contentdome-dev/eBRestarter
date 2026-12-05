namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortFileSystem
{
    bool FileExists(string path);
    bool DirectoryExists(string path);
    string CombinePaths(params string[] paths);
    string ResolveEnvironmentPath(string variable);
    void DeleteFile(string path);

    /// <summary>Deletes the folder with everything in it; a missing folder is no error.</summary>
    void DeleteDirectory(string path);
    void WriteAllText(string path, string content);

    /// <summary>
    /// Writes <paramref name="content"/> to a temporary file, flushes it to disk and then replaces
    /// <paramref name="path"/> in one step. The previous file is kept as <paramref name="backupPath"/>.
    /// A crash or power loss leaves either the old or the new file, never a partially written one.
    /// </summary>
    void WriteAllTextAtomic(string path, string content, string backupPath);

    void MoveFile(string sourcePath, string destinationPath, bool overwrite);

    string ReadAllText(string path);
    string[] ReadAllLines(string path);
    void CreateDirectory(string path);
    string? GetDirectoryName(string path);
    /// <summary>
    /// Opens the file for reading. While the stream is open, other programs can read the file but neither change nor
    /// delete it.
    /// </summary>
    Stream OpenRead(string path);
    string[] GetDirectories(string path, string searchPattern);
}
