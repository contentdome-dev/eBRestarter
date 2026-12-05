using Shouldly;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Writes only inside a unique temporary folder. Argument checks are only tested where the unchecked call
/// could not write outside that folder.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsFileSystemMutationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"eB_Mutation_FileSystem_{Guid.NewGuid():N}");
    private readonly AdapterWindowsFileSystem _sut = new();

    public AdapterWindowsFileSystemMutationTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void CreateDirectory_ShouldCreateNestedFolders()
    {
        string nested = Path.Combine(_directory, "a", "b");

        _sut.CreateDirectory(nested);

        Directory.Exists(nested).ShouldBeTrue();
    }

    [Fact]
    public void MoveFile_ShouldReplaceTheDestination_WhenOverwriteIsAllowed()
    {
        string source = WriteFile("source.txt", "new");
        string destination = WriteFile("destination.txt", "old");

        _sut.MoveFile(source, destination, overwrite: true);

        File.Exists(source).ShouldBeFalse();
        File.ReadAllText(destination).ShouldBe("new");
    }

    [Fact]
    public void MoveFile_ShouldThrowArgumentException_WhenTheDestinationIsBlank()
    {
        // The source does not exist, so even an unchecked call cannot move anything.
        Should.Throw<ArgumentException>(() => _sut.MoveFile(Path.Combine(_directory, "missing.txt"), "   ", overwrite: false));
    }

    [Fact]
    public void WriteAllTextAtomic_ShouldThrowArgumentNullException_WhenTheContentIsNull()
    {
        string path = Path.Combine(_directory, "config.json");

        Should.Throw<ArgumentNullException>(() => _sut.WriteAllTextAtomic(path, null!, path + ".bak"));
        File.Exists(path).ShouldBeFalse();
    }

    [Fact]
    public void WriteAllTextAtomic_ShouldThrowArgumentException_WhenTheBackupPathIsBlank()
    {
        // The target does not exist yet, so even an unchecked call would never write a backup.
        string path = Path.Combine(_directory, "config.json");

        Should.Throw<ArgumentException>(() => _sut.WriteAllTextAtomic(path, "{}", "   "));
        File.Exists(path).ShouldBeFalse();
    }

    [Fact]
    public void WriteAllTextAtomic_ShouldWriteUtf8WithoutByteOrderMark()
    {
        string path = Path.Combine(_directory, "config.json");

        _sut.WriteAllTextAtomic(path, "äöü", path + ".bak");

        File.ReadAllBytes(path).ShouldBe("äöü"u8.ToArray());
        File.Exists(path + ".tmp").ShouldBeFalse();
    }

    [Fact]
    public void OpenRead_ShouldReturnTheContentOfTheFile()
    {
        string path = WriteFile("data.txt", "content");

        using var reader = new StreamReader(_sut.OpenRead(path));

        reader.ReadToEnd().ShouldBe("content");
    }

    [Fact]
    public void GetDirectories_ShouldReturnTheMatchingSubfolders()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "Profile 1"));
        Directory.CreateDirectory(Path.Combine(_directory, "Other"));

        _sut.GetDirectories(_directory, "Profile *").ShouldBe([Path.Combine(_directory, "Profile 1")]);
    }

    [Fact]
    public void ReadAllLines_ShouldReturnEveryLine()
    {
        string path = WriteFile("lines.txt", "first\r\nsecond");

        _sut.ReadAllLines(path).ShouldBe(["first", "second"]);
    }

    [Fact]
    public void ResolveEnvironmentPath_ShouldReturnTheValueOfAnyEnvironmentVariable()
    {
        _sut.ResolveEnvironmentPath("SystemRoot").ShouldBe(Environment.GetEnvironmentVariable("SystemRoot"));
    }

    [Fact]
    public void ResolveEnvironmentPath_ShouldReturnAnEmptyStringInsteadOfNull_WhenTheVariableIsUnknown()
    {
        _sut.ResolveEnvironmentPath($"EB_UNKNOWN_{Guid.NewGuid():N}").ShouldBe(string.Empty);
    }

    private string WriteFile(string name, string content)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);

        return path;
    }

    [Fact]
    public void DeleteDirectory_ShouldDeleteTheFolderWithEverythingInIt()
    {
        string folder = Path.Combine(_directory, "Staging");
        Directory.CreateDirectory(Path.Combine(folder, "Inner"));
        File.WriteAllText(Path.Combine(folder, "Inner", "setup.exe"), "data");

        _sut.DeleteDirectory(folder);

        Directory.Exists(folder).ShouldBeFalse();
    }

    [Fact]
    public void DeleteDirectory_ShouldAcceptAFolderThatDoesNotExist()
    {
        Should.NotThrow(() => _sut.DeleteDirectory(Path.Combine(_directory, "Missing")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DeleteDirectory_ShouldRejectAMissingPath(string? path)
    {
        Should.Throw<ArgumentException>(() => _sut.DeleteDirectory(path!));
    }

    [Fact]
    public void OpenRead_ShouldLetOthersReadTheFile_ButNotChangeOrDeleteIt()
    {
        string file = Path.Combine(_directory, "setup.exe");
        File.WriteAllText(file, "data");

        using (_sut.OpenRead(file))
        {
            File.ReadAllText(file).ShouldBe("data");
            Should.Throw<IOException>(() => File.WriteAllText(file, "other"));
            Should.Throw<IOException>(() => File.Delete(file));
        }

        File.Delete(file);
        File.Exists(file).ShouldBeFalse();
    }
}
