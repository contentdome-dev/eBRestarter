using NSubstitute;
using Shouldly;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using NSubstitute.ExceptionExtensions;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using Microsoft.Extensions.Time.Testing;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Adapters.WindowsOS
{
    [Trait("Category", "Unit")]
    public class WindowsBrowserDiscoveryProviderTests
    {
        private readonly IOutboundPortBrowserFactory _mockBrowserFactory;

        public WindowsBrowserDiscoveryProviderTests()
        {
            _mockBrowserFactory = Substitute.For<IOutboundPortBrowserFactory>();
        }

        [Fact]
        public async Task GetInstalledBrowsersAsync_ShouldMapInstalledBrowserCorrectly()
        {
            AdapterWindowsBrowserDiscoveryProvider service = new(_mockBrowserFactory, Microsoft.Extensions.Logging.Abstractions.NullLogger<AdapterWindowsBrowserDiscoveryProvider>.Instance);
            int enumCount = Enum.GetValues<BrowserType>().Length;

            IOutboundPortBrowser mockInstalledBrowser = Substitute.For<IOutboundPortBrowser>();
            mockInstalledBrowser.IsInstalled.Returns(true);
            mockInstalledBrowser.BrowserVersion.Returns("120.0.6099.109");
            mockInstalledBrowser.DisplayName.Returns("Mocked Browser");
            mockInstalledBrowser.IconPath.Returns(@"C:\icon.exe");
            mockInstalledBrowser.DownloadUrl.Returns("https://download.com");

            _mockBrowserFactory
                .Create(Arg.Any<BrowserType>())
                .Returns(mockInstalledBrowser);

            IEnumerable<BrowserInfo> result = await service.FindInstalledBrowsersAsync();

            List<BrowserInfo> browserList = result.ToList();
            browserList.Count.ShouldBe(enumCount);

            BrowserInfo firstBrowser = browserList.First();
            firstBrowser.IsInstalled.ShouldBeTrue();
            firstBrowser.Version.ShouldBe("120.0.6099.109");
            firstBrowser.Name.ShouldBe("Mocked Browser");
            firstBrowser.IconPath.ShouldBe(@"C:\icon.exe");
            firstBrowser.DownloadUrl.ShouldBe("https://download.com");
        }

        [Fact]
        public async Task GetInstalledBrowsersAsync_ShouldMapUninstalledBrowserCorrectly()
        {
            AdapterWindowsBrowserDiscoveryProvider service = new(_mockBrowserFactory, Microsoft.Extensions.Logging.Abstractions.NullLogger<AdapterWindowsBrowserDiscoveryProvider>.Instance);

            IOutboundPortBrowser mockUninstalledBrowser = Substitute.For<IOutboundPortBrowser>();
            mockUninstalledBrowser.IsInstalled.Returns(false);
            mockUninstalledBrowser.BrowserVersion.Returns("ShouldBeIgnored");
            mockUninstalledBrowser.DisplayName.Returns("Missing Browser");

            _mockBrowserFactory
                .Create(Arg.Any<BrowserType>())
                .Returns(mockUninstalledBrowser);

            IEnumerable<BrowserInfo> result = await service.FindInstalledBrowsersAsync();

            BrowserInfo firstBrowser = result.First();
            firstBrowser.IsInstalled.ShouldBeFalse();
            firstBrowser.Version.ShouldBe("Not installed");
        }

        [Fact]
        public async Task GetInstalledBrowsersAsync_ShouldSkipBrowser_WhenFactoryThrowsNotSupportedException()
        {
            AdapterWindowsBrowserDiscoveryProvider service = new(_mockBrowserFactory, Microsoft.Extensions.Logging.Abstractions.NullLogger<AdapterWindowsBrowserDiscoveryProvider>.Instance);

            _mockBrowserFactory
                .Create(Arg.Any<BrowserType>())
                .Throws<NotSupportedException>();

            IEnumerable<BrowserInfo> result = await service.FindInstalledBrowsersAsync();

            result.ShouldBeEmpty();
        }

        [Fact]
        public async Task GetInstalledBrowsersAsync_ShouldHandleGeneralExceptions_Gracefully()
        {
            AdapterWindowsBrowserDiscoveryProvider service = new(_mockBrowserFactory, Microsoft.Extensions.Logging.Abstractions.NullLogger<AdapterWindowsBrowserDiscoveryProvider>.Instance);

            IOutboundPortBrowser buggyBrowserMock = Substitute.For<IOutboundPortBrowser>();
            buggyBrowserMock.IsInstalled.Throws(new InvalidOperationException("Registry Error"));

            _mockBrowserFactory
                .Create(Arg.Any<BrowserType>())
                .Returns(buggyBrowserMock);

            IEnumerable<BrowserInfo> result = await service.FindInstalledBrowsersAsync();

            result.ShouldBeEmpty();
        }

        [Fact]
        public async Task FindInstalledBrowsersAsync_ShouldTrackCacheHitsAndMissesAccurately_WhenInvokedAcrossTtlWindow()
        {
            FakeTimeProvider fakeTimeProvider = new();
            using AdapterWindowsBrowserDiscoveryProvider service = new(
                _mockBrowserFactory,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<AdapterWindowsBrowserDiscoveryProvider>.Instance,
                fakeTimeProvider);

            IOutboundPortBrowser mockBrowser = Substitute.For<IOutboundPortBrowser>();
            mockBrowser.IsInstalled.Returns(true);
            mockBrowser.BrowserVersion.Returns("130.0");
            mockBrowser.DisplayName.Returns("Chrome");
            mockBrowser.IconPath.Returns(@"C:\chrome.exe");
            mockBrowser.DownloadUrl.Returns("https://google.com");

            _mockBrowserFactory
                .Create(Arg.Any<BrowserType>())
                .Returns(mockBrowser);

            service.CacheHits.ShouldBe(0);
            service.CacheMisses.ShouldBe(0);

            IEnumerable<BrowserInfo> result1 = await service.FindInstalledBrowsersAsync();
            result1.ShouldNotBeEmpty();

            service.CacheMisses.ShouldBe(1);
            service.CacheHits.ShouldBe(0);

            fakeTimeProvider.Advance(TimeSpan.FromSeconds(10));
            IEnumerable<BrowserInfo> result2 = await service.FindInstalledBrowsersAsync();
            result2.ShouldNotBeEmpty();

            service.CacheMisses.ShouldBe(1);
            service.CacheHits.ShouldBe(1);

            fakeTimeProvider.Advance(TimeSpan.FromSeconds(10));
            IEnumerable<BrowserInfo> result3 = await service.FindInstalledBrowsersAsync();
            result3.ShouldNotBeEmpty();

            service.CacheMisses.ShouldBe(1);
            service.CacheHits.ShouldBe(2);

            fakeTimeProvider.Advance(TimeSpan.FromSeconds(15));
            IEnumerable<BrowserInfo> result4 = await service.FindInstalledBrowsersAsync();
            result4.ShouldNotBeEmpty();

            service.CacheMisses.ShouldBe(2);
            service.CacheHits.ShouldBe(2);

            fakeTimeProvider.Advance(TimeSpan.FromSeconds(5));
            IEnumerable<BrowserInfo> result5 = await service.FindInstalledBrowsersAsync();
            result5.ShouldNotBeEmpty();

            service.CacheMisses.ShouldBe(2);
            service.CacheHits.ShouldBe(3);
        }
    }
}


