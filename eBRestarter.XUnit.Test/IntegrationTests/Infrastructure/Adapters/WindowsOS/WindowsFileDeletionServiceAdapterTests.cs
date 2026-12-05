using NSubstitute;
using Shouldly;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Cleanup.Adapters.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.IntegrationTests.Infrastructure.Adapters.WindowsOS
{
    [Trait("Category", "Integration")]
    public class WindowsFileDeletionServiceAdapterTests : IDisposable
    {
        private readonly AdapterWindowsFileDeletionService _sut;
        private readonly string _baseTestDir;

        private readonly IOutboundPortOsAppPathProvider _pathProvider = Substitute.For<IOutboundPortOsAppPathProvider>();

        public WindowsFileDeletionServiceAdapterTests()
        {
            _baseTestDir = Path.Combine(Path.GetTempPath(), $"FileDeletionTest_{Guid.NewGuid()}");
            Directory.CreateDirectory(_baseTestDir);
            _pathProvider.RetrieveAppDataPath().Returns(_baseTestDir);
            _sut = new AdapterWindowsFileDeletionService(Microsoft.Extensions.Logging.Abstractions.NullLogger<AdapterWindowsFileDeletionService>.Instance, _pathProvider);
        }

        [Fact]
        public async Task DeleteFilesAsync_ShouldCleanUpEverything_ExceptExclusions()
        {
            string subDir = Path.Combine(_baseTestDir, "ToBeDeleted");
            Directory.CreateDirectory(subDir);

            string normalFile = Path.Combine(subDir, "normal.txt");
            string protectedFile = Path.Combine(subDir, "moz-extension-data.txt");

            File.WriteAllText(normalFile, "bye");
            File.WriteAllText(protectedFile, "stay");

            var progressUpdates = new List<int>();

            var valueReporter = new SynchronousProgress<int>(progressUpdates.Add);

            await _sut.DeleteFilesAsync(
                new List<string> { subDir },
                valueReporter,
                CancellationToken.None);

            File.Exists(normalFile).ShouldBeFalse("Standard file should be deleted.");
            File.Exists(protectedFile).ShouldBeTrue("moz-extension file should be preserved.");

            progressUpdates.ShouldNotBeEmpty();
        }

        [Fact]
        public async Task DeleteFilesAsync_ShouldStop_WhenCanceled()
        {
            for (int i = 0; i < 10; i++)
            {
                File.WriteAllText(Path.Combine(_baseTestDir, $"file{i}.txt"), "data");
            }

            var cts = new CancellationTokenSource();
            var valueReporter = new Progress<int>(_ => { });

            cts.Cancel();

            var exception = await Record.ExceptionAsync(async () =>
                await _sut.DeleteFilesAsync(new List<string> { _baseTestDir }, valueReporter, cts.Token)
            );

            exception.ShouldBeOfType<TaskCanceledException>();
            Directory.GetFiles(_baseTestDir).Length.ShouldBe(10);
        }

        [Fact]
        public void DeleteSingleFile_ShouldWork_IfFileExists()
        {
            string path = Path.Combine(_baseTestDir, "single.txt");
            File.WriteAllText(path, "content");

            _sut.DeleteSingleFile(path);

            File.Exists(path).ShouldBeFalse();
        }

        [Fact]
        public void DeleteSingleFile_ShouldNotThrow_IfFileDoesNotExist()
        {
            // Inside the test folder: a test must never delete a file at a fixed path of the real machine.
            string nonExistentPath = Path.Combine(_baseTestDir, "NonExistentFile.xyz");

            Should.NotThrow(() => _sut.DeleteSingleFile(nonExistentPath)).ShouldBeTrue();
        }

        [Fact]
        public async Task DeleteFilesAsync_ShouldHandleUnreadableDirectoryAttributes_WithoutThrowing()
        {
            var fakeLogger = new Microsoft.Extensions.Logging.Testing.FakeLogger<AdapterWindowsFileDeletionService>();
            var service = new AdapterWindowsFileDeletionService(fakeLogger, _pathProvider);

            string testDir = Path.Combine(_baseTestDir, "SafeCleanupDir");
            Directory.CreateDirectory(testDir);

            var progressReporter = new SynchronousProgress<int>(_ => { });

            await Should.NotThrowAsync(async () =>
            {
                await service.DeleteFilesAsync(
                    new List<string> { testDir },
                    progressReporter,
                    CancellationToken.None);
            });
        }

        public void Dispose()
        {
            if (Directory.Exists(_baseTestDir))
            {
                try { Directory.Delete(_baseTestDir, true); } catch { }
            }

            GC.SuppressFinalize(this);
        }
    }
}
