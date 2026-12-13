using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using System;
using Xunit;
using Microsoft.Extensions.Logging.Testing;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Gecko;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Factory;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Factories
{
    [Trait("Category", "Unit")]
    public class AdapterBrowserFactoryProviderAdapterTests
    {
        [Theory]
        [InlineData(BrowserType.Chrome, typeof(AdapterChromeBrowserWrapper))]
        [InlineData(BrowserType.Firefox, typeof(AdapterFirefoxBrowserWrapper))]
        [InlineData(BrowserType.Edge, typeof(AdapterEdgeBrowserWrapper))]
        [InlineData(BrowserType.Brave, typeof(AdapterBraveBrowserWrapper))]
        [InlineData(BrowserType.Vivaldi, typeof(AdapterVivaldiBrowserWrapper))]
        public void Create_ShouldReturnCorrectBrowserInstance_ForValidBrowserType(BrowserType inputType, Type expectedClassType)
        {
            IOutboundPortOsProcessControl mockProcess = Substitute.For<IOutboundPortOsProcessControl>();
            IOutboundPortSystemConfigurationRepository mockSettings = Substitute.For<IOutboundPortSystemConfigurationRepository>();
            IOutboundPortFileSystem mockFs = Substitute.For<IOutboundPortFileSystem>();

            AdapterChromeBrowserWrapper fakeChrome = new(mockProcess, mockSettings, mockFs, Substitute.For<IBrowserProcessService>(), Substitute.For<IOutboundPortOsAppPathProvider>(), new FakeLogger<AdapterChromeBrowserWrapper>());
            AdapterFirefoxBrowserWrapper fakeFirefox = new(mockProcess, mockSettings, mockFs, Substitute.For<IBrowserProcessService>(), Substitute.For<IOutboundPortOsAppPathProvider>(), new FakeLogger<AdapterFirefoxBrowserWrapper>());
            AdapterEdgeBrowserWrapper fakeEdge = new(mockProcess, mockSettings, mockFs, Substitute.For<IBrowserProcessService>(), Substitute.For<IOutboundPortOsAppPathProvider>(), new FakeLogger<AdapterEdgeBrowserWrapper>());
            AdapterBraveBrowserWrapper fakeBrave = new(mockProcess, mockSettings, mockFs, Substitute.For<IBrowserProcessService>(), Substitute.For<IOutboundPortOsAppPathProvider>(), new FakeLogger<AdapterBraveBrowserWrapper>());
            AdapterVivaldiBrowserWrapper fakeVivaldi = new(mockProcess, mockSettings, mockFs, Substitute.For<IBrowserProcessService>(), Substitute.For<IOutboundPortOsAppPathProvider>(), new FakeLogger<AdapterVivaldiBrowserWrapper>());

            ServiceCollection services = new();
            services.AddKeyedSingleton<IOutboundPortBrowser>(BrowserType.Chrome, fakeChrome);
            services.AddKeyedSingleton<IOutboundPortBrowser>(BrowserType.Firefox, fakeFirefox);
            services.AddKeyedSingleton<IOutboundPortBrowser>(BrowserType.Edge, fakeEdge);
            services.AddKeyedSingleton<IOutboundPortBrowser>(BrowserType.Brave, fakeBrave);
            services.AddKeyedSingleton<IOutboundPortBrowser>(BrowserType.Vivaldi, fakeVivaldi);

            AdapterBrowserFactory factory = new(services.BuildServiceProvider());

            IOutboundPortBrowser result = factory.Create(inputType);

            result.ShouldNotBeNull();
            result.ShouldBeOfType(expectedClassType);
        }

        [Fact]
        public void Create_ShouldThrowNotSupportedException_ForInvalidBrowserType()
        {
            AdapterBrowserFactory factory = new(new ServiceCollection().BuildServiceProvider());

            BrowserType invalidBrowserType = (BrowserType)999;

            Action act = () => factory.Create(invalidBrowserType);

            NotSupportedException exception = act.ShouldThrow<NotSupportedException>();
            exception.Message.ShouldContain("is not supported");
            exception.Message.ShouldContain(nameof(AdapterBrowserFactory));
        }

        [Fact]
        public void Create_ShouldResolveBrowser_ViaKeyedServices()
        {
            ServiceCollection services = new();
            IOutboundPortOsProcessControl mockProcess = Substitute.For<IOutboundPortOsProcessControl>();
            IOutboundPortSystemConfigurationRepository mockSettings = Substitute.For<IOutboundPortSystemConfigurationRepository>();
            IOutboundPortFileSystem mockFs = Substitute.For<IOutboundPortFileSystem>();
            AdapterChromeBrowserWrapper fakeChrome = new(mockProcess, mockSettings, mockFs, Substitute.For<IBrowserProcessService>(), Substitute.For<IOutboundPortOsAppPathProvider>(), new FakeLogger<AdapterChromeBrowserWrapper>());

            services.AddKeyedSingleton<IOutboundPortBrowser>(BrowserType.Chrome, fakeChrome);
            ServiceProvider sp = services.BuildServiceProvider();
            AdapterBrowserFactory factory = new(sp);

            IOutboundPortBrowser result = factory.Create(BrowserType.Chrome);

            result.ShouldBeSameAs(fakeChrome);
        }

    }
}
