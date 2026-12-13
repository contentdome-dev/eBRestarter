using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using System;
using Xunit;
using NSubstitute.ExceptionExtensions;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.UseCases
{
    [Trait("Category", "Unit")]
    public class ToggleEdgeStartupBoostUseCaseTests
    {
        private readonly IOutboundPortBrowserConfigRepository _mockStartupService;
        private readonly IOutboundPortBrowserFactory _mockBrowserFactory;
        private readonly IOutboundPortBrowser _mockEdgeBrowser;
        private readonly FakeLogger<ToggleEdgeStartupBoostUseCase> _mockLogger;
        private readonly ToggleEdgeStartupBoostUseCase _sut;

        public ToggleEdgeStartupBoostUseCaseTests()
        {
            _mockStartupService = Substitute.For<IOutboundPortBrowserConfigRepository>();
            _mockBrowserFactory = Substitute.For<IOutboundPortBrowserFactory>();
            _mockEdgeBrowser = Substitute.For<IOutboundPortBrowser>();
            _mockLogger = new FakeLogger<ToggleEdgeStartupBoostUseCase>();

            _mockBrowserFactory
                .Create(BrowserType.Edge)
                .Returns(_mockEdgeBrowser);

            _sut = new ToggleEdgeStartupBoostUseCase(
                _mockBrowserFactory,
                _mockLogger,
                _mockStartupService,
                Substitute.For<IOutboundPortSystemInfoProvider>());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void IsEnabled_ShouldReturnExactStateFromStartupService(bool expectedState)
        {
            _mockStartupService.IsBrowserStartupBoostEnabled().Returns(expectedState);

            bool result = _sut.IsEnabled();

            result.ShouldBe(expectedState);
            _mockStartupService.Received(1).IsBrowserStartupBoostEnabled();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void IsEdgeInstalled_ShouldReturnStateFromEdgeBrowserInstance(bool isInstalled)
        {
            _mockEdgeBrowser.IsInstalled.Returns(isInstalled);

            bool result = _sut.IsEdgeInstalled();

            result.ShouldBe(isInstalled);

            _mockBrowserFactory.Received(1).Create(BrowserType.Edge);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Toggle_ShouldCallStartupService_AndReturnSuccess(bool targetState)
        {
            ToggleEdgeStartupBoostResponse result = _sut.Toggle(targetState);

            _mockStartupService.Received(1).SetBrowserStartupBoost(targetState);

            result.Success.ShouldBeTrue();
            result.NewState.ShouldBe(targetState);
        }

        [Fact]
        public void Toggle_ShouldCatchException_AndReturnFailureResponse()
        {
            _mockStartupService
                .When(s => s.SetBrowserStartupBoost(Arg.Any<bool>()))
                .Do(_ => throw new UnauthorizedAccessException("Zugriff auf Registry verweigert."));

            ToggleEdgeStartupBoostResponse result = _sut.Toggle(true);

            result.Success.ShouldBeFalse();

            result.NewState.ShouldBeFalse();


            FakeLogRecord entry = _mockLogger.Collector.GetSnapshot().ShouldHaveSingleItem();
            entry.Level.ShouldBe(LogLevel.Error);
            entry.Id.Id.ShouldBe(LogEventIds.OperatingSystem.EdgeStartupBoostChanged);
            entry.Exception.ShouldBeOfType<UnauthorizedAccessException>();
        }
    }
}


