using eBRestarter.Application.Platform.Ports.Outbound;
using System.Text;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsFileSystem : IOutboundPortFileSystem
{

    private const string AppDataEnvironmentVariableName = "appdata";
    private const string LocalAppDataEnvironmentVariableName = "localappdata";
    private const string ProgramFilesEnvironmentVariableName = "programfiles";
    private const string ProgramFilesX86EnvironmentVariableName = "programfiles(x86)";
    private const string TempFileSuffix = ".tmp";

    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);


    public string CombinePaths(params string[] paths)
    {
        return Path.Combine(paths);
    }

    public void CreateDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        Directory.CreateDirectory(path);
    }

    public void DeleteFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public void DeleteDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    public bool DirectoryExists(string path)
    {
        return Directory.Exists(path);
    }

    public void MoveFile(string sourcePath, string destinationPath, bool overwrite)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        File.Move(sourcePath, destinationPath, overwrite);
    }

    public void WriteAllTextAtomic(string path, string content, string backupPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);

        string tempPath = path + TempFileSuffix;

        using (FileStream stream = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 4096, FileOptions.WriteThrough))

        using (StreamWriter writer = new(stream, Utf8WithoutBom))
        {
            writer.Write(content);
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }

        if (File.Exists(path))
        {
            File.Replace(tempPath, path, backupPath, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tempPath, path);
        }
    }

    public bool FileExists(string path)
    {
        return File.Exists(path);
    }

    public string[] GetDirectories(string path, string searchPattern)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Directory.GetDirectories(path, searchPattern);
    }

    public string? GetDirectoryName(string path)
    {
        return Path.GetDirectoryName(path);
    }

    public Stream OpenRead(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return File.OpenRead(path);
    }

    public string[] ReadAllLines(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return File.ReadAllLines(path);
    }

    public string ReadAllText(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return File.ReadAllText(path);
    }

    public string ResolveEnvironmentPath(string variable)
    {
        string? path = Environment.GetEnvironmentVariable(variable);

        if (string.IsNullOrEmpty(path) is false)
        {
            return path;
        }

        if (string.Equals(variable, AppDataEnvironmentVariableName, StringComparison.OrdinalIgnoreCase))
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        }

        if (string.Equals(variable, LocalAppDataEnvironmentVariableName, StringComparison.OrdinalIgnoreCase))
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        if (string.Equals(variable, ProgramFilesEnvironmentVariableName, StringComparison.OrdinalIgnoreCase))
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        }

        if (string.Equals(variable, ProgramFilesX86EnvironmentVariableName, StringComparison.OrdinalIgnoreCase))
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        }

        return string.Empty;
    }

    public void WriteAllText(string path, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        File.WriteAllText(path, content);
    }
}
