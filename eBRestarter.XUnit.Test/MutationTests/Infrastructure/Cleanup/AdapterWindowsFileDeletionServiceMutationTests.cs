using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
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
    private readonly IOutboundPortOsAppPathProvider _pathProvider = Substitute.For<IOutboundPortOsAppPathProvider>();
    private readonly AdapterWindowsFileDeletionService _sut;
    private readonly List<string> _deniedFolders = [];

    public AdapterWindowsFileDeletionServiceMutationTests()
    {
        Directory.CreateDirectory(_root);

        // The test folder plays eBRestarter's data folder: links below it are checked up to this folder.
        _pathProvider.RetrieveAppDataPath().Returns(_root);
        _sut = new(NullLogger<AdapterWindowsFileDeletionService>.Instance, _pathProvider);
    }

    public void Dispose()
    {
        foreach (string folder in _deniedFolders)
        {
            AllowListing(folder);
        }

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
        var sut = new AdapterWindowsFileDeletionService(logger, _pathProvider);

        using (new FileStream(Path.Combine(folder, "0_locked.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), cancellation.Token);
        }

        File.Exists(Path.Combine(folder, "1_remaining.txt")).ShouldBeTrue();
        File.Exists(Path.Combine(folder, "2_remaining.txt")).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldSkipAMissingFolderQuietlyAndContinue()
    {
        string missing = Path.Combine(_root, "missing");
        string existing = CreateFolderWithFiles("existing", "a.txt");
        List<int> reports = [];
        var logger = new FakeLogger<AdapterWindowsFileDeletionService>();
        var sut = new AdapterWindowsFileDeletionService(logger, _pathProvider);

        int notDeleted = await sut.DeleteFilesAsync(new[] { missing, existing }, new SynchronousProgress<int>(reports.Add), TestContext.Current.CancellationToken);

        notDeleted.ShouldBe(0);
        Directory.Exists(existing).ShouldBeFalse();
        reports.ShouldBe([1, 2, 2]);
        logger.Collector.GetSnapshot().ShouldNotContain(entry => entry.Level >= LogLevel.Warning);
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

    [Fact]
    public async Task DeleteFilesAsync_ShouldCleanTheOtherFolders_WhenASubfolderCannotBeRead()
    {
        string cache = CreateFolderWithFiles("Cache", "a.bin");
        string blocked = Path.Combine(cache, "Blocked");
        Directory.CreateDirectory(blocked);
        File.WriteAllText(Path.Combine(blocked, "kept.bin"), "data");
        string other = Path.Combine(cache, "Other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "b.bin"), "data");
        string cookies = CreateFolderWithFiles("Cookies", "cookie.db");
        DenyListing(blocked);

        int notDeleted = await _sut.DeleteFilesAsync(new[] { cache, cookies }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

        notDeleted.ShouldBe(1);
        File.Exists(Path.Combine(cache, "a.bin")).ShouldBeFalse();
        File.Exists(Path.Combine(other, "b.bin")).ShouldBeFalse();
        Directory.Exists(cookies).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldCountTheFilesThatAreInUse_AndReportThemAsWarning()
    {
        string folder = CreateFolderWithFiles("cache", "locked.bin", "free.bin");
        var logger = new FakeLogger<AdapterWindowsFileDeletionService>();
        var sut = new AdapterWindowsFileDeletionService(logger, _pathProvider);
        int notDeleted;

        using (new FileStream(Path.Combine(folder, "locked.bin"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            notDeleted = await sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);
        }

        notDeleted.ShouldBe(1);
        File.Exists(Path.Combine(folder, "free.bin")).ShouldBeFalse();
        var warning = logger.Collector.GetSnapshot().Where(entry => entry.Level == LogLevel.Warning).ShouldHaveSingleItem();
        warning.Id.Id.ShouldBe(LogEventIds.Browser.BrowserCacheFilesNotDeleted);
        warning.Message.ShouldContain("1 files");
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldReportNothingLeft_WhenEverythingWasDeleted()
    {
        string folder = CreateFolderWithFiles("cache", "a.bin", "b.bin");
        var logger = new FakeLogger<AdapterWindowsFileDeletionService>();
        var sut = new AdapterWindowsFileDeletionService(logger, _pathProvider);

        int notDeleted = await sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

        notDeleted.ShouldBe(0);
        Directory.Exists(folder).ShouldBeFalse();
        logger.Collector.GetSnapshot().ShouldNotContain(entry => entry.Id.Id == LogEventIds.Browser.BrowserCacheFilesNotDeleted);
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldSkipAFolderBehindALinkBelowTheDataFolder()
    {
        string outsideFolder = CreateFolderWithFiles(Path.Combine("Outside", "Cache"), "keep.txt");
        string profiles = Path.Combine(_root, "Profiles");
        Directory.CreateDirectory(profiles);
        string link = Path.Combine(profiles, "Chrome");
        DirectoryJunction.Create(link, Path.GetDirectoryName(outsideFolder)!);

        try
        {
            int notDeleted = await _sut.DeleteFilesAsync(new[] { Path.Combine(link, "Cache") }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

            notDeleted.ShouldBe(0);
            File.Exists(Path.Combine(outsideFolder, "keep.txt")).ShouldBeTrue();
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldKeepTheDataOfFirefoxExtensions_WithoutCountingItAsLeftOver()
    {
        string folder = CreateFolderWithFiles("storage", "moz-extension+++0001.sqlite", "cache.bin");

        int notDeleted = await _sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

        notDeleted.ShouldBe(0);
        File.Exists(Path.Combine(folder, "moz-extension+++0001.sqlite")).ShouldBeTrue();
        File.Exists(Path.Combine(folder, "cache.bin")).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldCleanAFolderDeepBelowTheDataFolder_WhenNoFolderOnTheWayIsALink()
    {
        string folder = CreateFolderWithFiles(Path.Combine("Profiles", "Chrome", "Cache"), "a.bin");

        int notDeleted = await _sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

        notDeleted.ShouldBe(0);
        Directory.Exists(folder).ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DeleteFilesAsync_ShouldOnlyCheckTheFolderItself_WhenTheDataFolderIsUnknown(string appDataPath)
    {
        string folder = CreateFolderWithFiles(Path.Combine("Profiles", "Chrome", "Cache"), "a.bin");
        _pathProvider.RetrieveAppDataPath().Returns(appDataPath);

        int notDeleted = await _sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

        notDeleted.ShouldBe(0);
        Directory.Exists(folder).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteFilesAsync_ShouldOnlyCheckTheFolderItself_WhenItIsOutsideTheDataFolder()
    {
        string folder = CreateFolderWithFiles("cache", "a.bin");
        _pathProvider.RetrieveAppDataPath().Returns(Path.Combine(_root, "elsewhere"));

        int notDeleted = await _sut.DeleteFilesAsync(new[] { folder }, new SynchronousProgress<int>(_ => { }), CancellationToken.None);

        notDeleted.ShouldBe(0);
        Directory.Exists(folder).ShouldBeFalse();
    }

    [Fact]
    public void DeleteSingleFile_ShouldReportWhetherTheFileIsGone()
    {
        string folder = CreateFolderWithFiles("files", "free.bin", "locked.bin");

        _sut.DeleteSingleFile(Path.Combine(folder, "free.bin")).ShouldBeTrue();
        _sut.DeleteSingleFile(Path.Combine(folder, "missing.bin")).ShouldBeTrue();

        using (new FileStream(Path.Combine(folder, "locked.bin"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _sut.DeleteSingleFile(Path.Combine(folder, "locked.bin")).ShouldBeFalse();
        }
    }

    private void DenyListing(string folder)
    {
        var directory = new DirectoryInfo(folder);
        var security = directory.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny));
        directory.SetAccessControl(security);
        _deniedFolders.Add(folder);
    }

    private static void AllowListing(string folder)
    {
        var directory = new DirectoryInfo(folder);
        var security = directory.GetAccessControl();
        security.RemoveAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny));
        directory.SetAccessControl(security);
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
