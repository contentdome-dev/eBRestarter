using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Shouldly;
using eBRestarter.Infrastructure.Cleanup.Adapters.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Cleanup;

/// <summary>
/// Every folder handed to the service lies inside a unique temporary folder that the test deletes.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsFileDeletionServiceMutationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"eB_Mutation_Deletion_{Guid.NewGuid():N}");
    private readonly AdapterWindowsFileDeletionService _sut = new(NullLogger<AdapterWindowsFileDeletionService>.Instance);

    public AdapterWindowsFileDeletionServiceMutationTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void DeleteFilesAsync_ShouldThrowArgumentNullException_WhenTheFoldersAreNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.DeleteFilesAsync(null!, new SynchronousProgress<int>(_ => { }), CancellationToken.None));
    }

    [Fact]
    public void DeleteFilesAsync_ShouldThrowArgumentNullException_WhenTheReporterIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.DeleteFilesAsync(Array.Empty<string>(), null!, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldRemoveTheEmptiedFoldersAndReportEveryFolder()
    {
        string first = CreateFolderWithFiles("first", "a.txt", "b.txt");
        string second = CreateFolderWithFiles("second", "c.txt");
        List<int> reports = [];

        await _sut.DeleteFilesAsync(new[] { first, second }, new SynchronousProgress<int>(reports.Add), TestContext.Current.CancellationToken);

        Directory.Exists(first).ShouldBeFalse();
        Directory.Exists(second).ShouldBeFalse();
        reports.ShouldBe([1, 2, 2]);
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldDeleteFilesInSubfoldersButKeepTheFolders()
    {
        string folder = CreateFolderWithFiles("cache", "top.txt");
        string subfolder = Path.Combine(folder, "nested");
        Directory.CreateDirectory(subfolder);
        File.WriteAllText(Path.Combine(subfolder, "deep.txt"), "data");

        await _sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), TestContext.Current.CancellationToken);

        Directory.Exists(subfolder).ShouldBeTrue();
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldStopBeforeTheNextFolder_WhenCanceledInBetween()
    {
        string first = CreateFolderWithFiles("first", "a.txt");
        string second = CreateFolderWithFiles("second", "b.txt");
        using var cancellation = new CancellationTokenSource();
        List<int> reports = [];
        var reporter = new SynchronousProgress<int>(report =>
        {
            reports.Add(report);
            cancellation.Cancel();
        });

        await _sut.DeleteFilesAsync(new[] { first, second }, reporter, cancellation.Token);

        Directory.Exists(first).ShouldBeFalse();
        File.Exists(Path.Combine(second, "b.txt")).ShouldBeTrue();
        reports.ShouldBe([1]);
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldStopInsideAFolder_WhenCanceledBetweenTwoFiles()
    {
        string folder = CreateFolderWithFiles("cache", "0_locked.txt", "1_remaining.txt", "2_remaining.txt");
        using var cancellation = new CancellationTokenSource();

        // The failed deletion of the locked file is the only point inside a folder where the test can cancel.
        var logger = new FakeLogger<AdapterWindowsFileDeletionService>(
            FakeLogCollector.Create(new FakeLogCollectorOptions { OutputSink = _ => cancellation.Cancel() }));
        var sut = new AdapterWindowsFileDeletionService(logger);

        using (new FileStream(Path.Combine(folder, "0_locked.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), cancellation.Token);
        }

        File.Exists(Path.Combine(folder, "1_remaining.txt")).ShouldBeTrue();
        File.Exists(Path.Combine(folder, "2_remaining.txt")).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldSkipAMissingFolderAndContinue()
    {
        string missing = Path.Combine(_root, "missing");
        string existing = CreateFolderWithFiles("existing", "a.txt");
        List<int> reports = [];

        await _sut.DeleteFilesAsync(new[] { missing, existing }, new SynchronousProgress<int>(reports.Add), TestContext.Current.CancellationToken);

        Directory.Exists(existing).ShouldBeFalse();
        reports.ShouldBe([1, 2, 2]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DeleteSingleFile_ShouldThrowArgumentException_WhenThePathIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => _sut.DeleteSingleFile(path!));
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldNotFollowAJunction_OutOfTheFolder()
    {
        string outsideFolder = CreateFolderWithFiles("Outside", "keep.txt");
        string cacheFolder = CreateFolderWithFiles("Cache", "cache.bin");
        string junction = Path.Combine(cacheFolder, "Link");
        DirectoryJunction.Create(junction, outsideFolder);

        try
        {
            File.Exists(Path.Combine(junction, "keep.txt")).ShouldBeTrue("The junction must lead to the outside folder.");

            await _sut.DeleteFilesAsync(new[] { cacheFolder }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

            File.Exists(Path.Combine(outsideFolder, "keep.txt")).ShouldBeTrue();
            File.Exists(Path.Combine(cacheFolder, "cache.bin")).ShouldBeFalse();
        }
        finally
        {
            // Without "recursive" only the junction itself is removed, never the files it leads to.
            Directory.Delete(junction);
        }
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldSkipAFolderThatIsAJunction()
    {
        string outsideFolder = CreateFolderWithFiles("Outside", "keep.txt");
        string junction = Path.Combine(_root, "Cache");
        DirectoryJunction.Create(junction, outsideFolder);

        try
        {
            await _sut.DeleteFilesAsync(new[] { junction }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

            File.Exists(Path.Combine(outsideFolder, "keep.txt")).ShouldBeTrue();
            Directory.Exists(junction).ShouldBeTrue();
        }
        finally
        {
            if (Directory.Exists(junction))
            {
                Directory.Delete(junction);
            }
        }
    }

    private string CreateFolderWithFiles(string name, params string[] fileNames)
    {
        string folder = Path.Combine(_root, name);
        Directory.CreateDirectory(folder);

        foreach (string fileName in fileNames)
        {
            File.WriteAllText(Path.Combine(folder, fileName), "data");
        }

        return folder;
    }
}
