using NSubstitute;
using Shouldly;
using Xunit;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Providers;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Providers;

[Trait("Category", "Unit")]
public class StartupConfigProviderTests
{
    [Fact]
    public void RetrieveStartupPreferences_ReturnsCorrectPreferences_WithoutSaving()
    {
        var config = new AppConfig
        {
            Settings = new GeneralSettings { Language = 0, Theme = "Dark" }
        };

        var mockConfigService = Substitute.For<IOutboundPortEVisitorConfigRepository>();
        mockConfigService.LoadConfig().Returns(config);

        var sut = new StartupConfigProvider(new SettingsStoreService(mockConfigService));

        var prefs = sut.RetrieveStartupPreferences();

        prefs.LanguageCode.ShouldBe("de-DE");
        prefs.ThemeName.ShouldBe("Dark");
        mockConfigService.DidNotReceive().SaveConfig(Arg.Any<AppConfig>());
    }
}


