using NSubstitute;
using Shouldly;
using System.Threading.Tasks;
using Xunit;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Application.Settings.UseCases;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.UseCases
{
    [Trait("Category", "Unit")]
    public class ToggleAppAutoStartUseCaseTests
    {
        private readonly IOutboundPortAutoStartRepository _mockStartupManager;
        private readonly IOutboundPortEVisitorConfigRepository _mockConfigService;
        private readonly ToggleAppAutoStartUseCase _sut;

        public ToggleAppAutoStartUseCaseTests()
        {
            _mockStartupManager = Substitute.For<IOutboundPortAutoStartRepository>();
            _mockConfigService = Substitute.For<IOutboundPortEVisitorConfigRepository>();

            _sut =
            new ToggleAppAutoStartUseCase(
                new SettingsStoreService(_mockConfigService),
                _mockStartupManager);
        }

        [Fact]
        public async Task InitializeAndGetStateAsync_ShouldEnableInOs_WhenConfigIsTrueAndOsIsFalse()
        {
            AppConfig config = new() { Settings = new GeneralSettings { StartWithWindows = true } };
            _mockConfigService.LoadConfig().Returns(config);

            _mockStartupManager.IsAutoStartEnabledAsync().Returns(false, true);

            bool result = await _sut.InitializeAndGetStateAsync();

            result.ShouldBeTrue();

            await _mockStartupManager.Received(1).EnableAutoStartAsync();
        }

        [Fact]
        public async Task InitializeAndGetStateAsync_ShouldReportOff_WhenTheTaskManagerKeepsTheAutostartSwitchedOff()
        {
            _mockConfigService.LoadConfig().Returns(new AppConfig { Settings = new GeneralSettings { StartWithWindows = true } });
            _mockStartupManager.IsAutoStartEnabledAsync().Returns(false);

            bool result = await _sut.InitializeAndGetStateAsync();

            result.ShouldBeFalse();
            await _mockStartupManager.Received(1).EnableAutoStartAsync();
        }

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public async Task ToggleAsync_ShouldReturnWhetherWindowsNowStartsTheApp(bool shouldEnable, bool isEnabledInOs, bool expected)
        {
            _mockConfigService.LoadConfig().Returns(new AppConfig());
            _mockStartupManager.IsAutoStartEnabledAsync().Returns(isEnabledInOs);

            (await _sut.ToggleAsync(shouldEnable)).ShouldBe(expected);
        }

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(false, false, false)]
        [InlineData(false, true, true)]
        public async Task InitializeAndGetStateAsync_ShouldReturnOsState_WhenNoSyncNeeded(
            bool configState, bool osState, bool expectedResult)
        {
            AppConfig config = new() { Settings = new GeneralSettings { StartWithWindows = configState } };
            _mockConfigService.LoadConfig().Returns(config);
            _mockStartupManager.IsAutoStartEnabledAsync().Returns(osState);

            bool result = await _sut.InitializeAndGetStateAsync();

            result.ShouldBe(expectedResult);

            await _mockStartupManager.DidNotReceive().EnableAutoStartAsync();
            await _mockStartupManager.DidNotReceive().DisableAutoStartAsync();
        }

        [Fact]
        public async Task ToggleAsync_ShouldEnableInOs_AndSaveConfig_WhenTrue()
        {
            AppConfig initialConfig = new() { Settings = new GeneralSettings { StartWithWindows = false } };
            _mockConfigService.LoadConfig().Returns(initialConfig);

            AppConfig? savedConfig = null;
            _mockConfigService.When(s => s.SaveConfig(Arg.Any<AppConfig>()))
                .Do(ci => savedConfig = ci.Arg<AppConfig>());

            await _sut.ToggleAsync(true);

            await _mockStartupManager.Received(1).EnableAutoStartAsync();
            await _mockStartupManager.DidNotReceive().DisableAutoStartAsync();

            _mockConfigService.Received(1).SaveConfig(Arg.Any<AppConfig>());
            savedConfig.ShouldNotBeNull();
            savedConfig.Settings.StartWithWindows.ShouldBeTrue();
        }

        [Fact]
        public async Task ToggleAsync_ShouldDisableInOs_AndSaveConfig_WhenFalse()
        {
            AppConfig initialConfig = new() { Settings = new GeneralSettings { StartWithWindows = true } };
            _mockConfigService.LoadConfig().Returns(initialConfig);

            AppConfig? savedConfig = null;
            _mockConfigService.When(s => s.SaveConfig(Arg.Any<AppConfig>()))
                .Do(ci => savedConfig = ci.Arg<AppConfig>());

            await _sut.ToggleAsync(false);

            await _mockStartupManager.Received(1).DisableAutoStartAsync();
            await _mockStartupManager.DidNotReceive().EnableAutoStartAsync();

            _mockConfigService.Received(1).SaveConfig(Arg.Any<AppConfig>());
            savedConfig.ShouldNotBeNull();
            savedConfig.Settings.StartWithWindows.ShouldBeFalse();
        }
    }
}


