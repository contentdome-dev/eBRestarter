using NSubstitute;
using Shouldly;
using System.IO;
using Xunit;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Handlers.WindowsOS
{
    [Trait("Category", "Unit")]
    public class WindowsOsPathProviderAdapterTests
    {
        private readonly IOutboundPortAppPathProvider _mockPathProvider;
        private readonly AdapterWindowsOsAppPathProvider _sut;

        public WindowsOsPathProviderAdapterTests()
        {
            _mockPathProvider = Substitute.For<IOutboundPortAppPathProvider>();

            _sut = new AdapterWindowsOsAppPathProvider(_mockPathProvider);
        }

        [Fact]
        public void GetAppDataPath_ShouldCombineLocalAppData_WithSkylarAndAppFolder()
        {
            string fakeLocalAppData = @"C:\FakeUsers\Max\AppData\Local";
            _mockPathProvider.RetrieveLocalAppDataDirectory().Returns(fakeLocalAppData);

            string expectedPath = Path.Combine(fakeLocalAppData, "Skylar", "eBRestarter");

            string actualPath = _sut.RetrieveAppDataPath();

            actualPath.ShouldBe(expectedPath);
        }

        [Fact]
        public void GetDownloadsPath_ShouldUseAFolderOfTheAppInsteadOfTheUsersDownloads()
        {
            string fakeLocalAppData = @"C:\FakeUsers\Max\AppData\Local";
            _mockPathProvider.RetrieveLocalAppDataDirectory().Returns(fakeLocalAppData);

            string expectedPath = Path.Combine(fakeLocalAppData, "Skylar", "eBRestarter", "Downloads");

            string actualPath = _sut.RetrieveDownloadsPath();

            actualPath.ShouldBe(expectedPath);
        }

        [Fact]
        public void GetConfigFilePath_ShouldCombineAppDataPath_WithConfigFileName()
        {
            string fakeLocalAppData = @"C:\FakeUsers\Max\AppData\Local";
            _mockPathProvider.RetrieveLocalAppDataDirectory().Returns(fakeLocalAppData);

            string expectedPath = Path.Combine(fakeLocalAppData, "Skylar", "eBRestarter", "eBRestarterConfig.json");

            string actualPath = _sut.RetrieveConfigFilePath();

            actualPath.ShouldBe(expectedPath);
        }

        [Fact]
        public void GetLogDirectoryPath_ShouldCombineAppDataPath_WithLogFolderName()
        {
            string fakeLocalAppData = @"C:\FakeUsers\Max\AppData\Local";
            _mockPathProvider.RetrieveLocalAppDataDirectory().Returns(fakeLocalAppData);

            string expectedPath = Path.Combine(fakeLocalAppData, "Skylar", "eBRestarter", "logs");

            string actualPath = _sut.RetrieveLogDirectoryPath();

            actualPath.ShouldBe(expectedPath);
        }
    }
}
