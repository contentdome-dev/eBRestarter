using NSubstitute;
using Shouldly;
using Xunit;
using eBRestarter.Application.Settings.BehavioralComponents.Providers;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Application.Settings.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Providers;

[Trait("Category", "Unit")]
public class StartupConfigProviderTests
{
    [Fact]
    public void RetrieveStartupPreferences_ReturnsCorrectPreferences_WithoutSaving()
    {
        AppConfig config = new()
        {
            Settings = new GeneralSettings { Language = 0, Theme = "Dark" }
        };

        IOutboundPortEVisitorConfigRepository mockConfigService = Substitute.For<IOutboundPortEVisitorConfigRepository>();
        mockConfigService.LoadConfig().Returns(config);

        StartupConfigProvider sut = new(new SettingsStoreService(mockConfigService));

        StartupDisplayPreferences prefs = sut.RetrieveStartupPreferences();

        prefs.LanguageCode.ShouldBe("de-DE");
        prefs.ThemeName.ShouldBe("Dark");
        mockConfigService.DidNotReceive().SaveConfig(Arg.Any<AppConfig>());
    }
}


