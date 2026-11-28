using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Settings;

[Trait("Category", "Unit")]
public sealed class AdapterEncryptedEVisitorConfigRepositoryDecoratorTests
{
    private readonly IOutboundPortEVisitorConfigRepository _inner = Substitute.For<IOutboundPortEVisitorConfigRepository>();
    private readonly IOutboundPortEncryption _encryption = Substitute.For<IOutboundPortEncryption>();
    private readonly AdapterEncryptedEVisitorConfigRepositoryDecorator _sut;

    public AdapterEncryptedEVisitorConfigRepositoryDecoratorTests()
    {
        _sut = new AdapterEncryptedEVisitorConfigRepositoryDecorator(_inner, _encryption, NullLogger<AdapterEncryptedEVisitorConfigRepositoryDecorator>.Instance);
    }

    private static AppConfig WithKey(string key) => new() { Settings = new GeneralSettings { ApiUsername = "user", ApiKey = key } };

    [Fact]
    public void LoadConfig_ShouldDecryptTheApiKey()
    {
        _inner.LoadConfig().Returns(WithKey("cipher"));
        _encryption.Decrypt("cipher").Returns("plain");

        _sut.LoadConfig().Settings.ApiKey.ShouldBe("plain");
    }

    [Fact]
    public void LoadConfig_ShouldReturnAnEmptyKey_WhenDecryptionFails()
    {
        _inner.LoadConfig().Returns(WithKey("cipher"));
        _encryption.Decrypt(Arg.Any<string>()).Throws(new InvalidOperationException("wrong user"));

        _sut.LoadConfig().Settings.ApiKey.ShouldBeEmpty();
    }

    [Fact]
    public void SaveConfig_ShouldForwardTheEncryptedKey_WithoutChangingTheCallersConfig()
    {
        var config = WithKey("plain");
        _encryption.Encrypt("plain").Returns("cipher");

        _sut.SaveConfig(config);

        _inner.Received(1).SaveConfig(Arg.Is<AppConfig>(saved => saved.Settings.ApiKey == "cipher" && saved.Settings.ApiUsername == "user"));
        config.Settings.ApiKey.ShouldBe("plain");
    }

    [Fact]
    public void SaveConfig_ShouldNotWritePlainText_WhenEncryptionReturnsNothing()
    {
        _encryption.Encrypt(Arg.Any<string>()).Returns(string.Empty);

        Should.Throw<InvalidOperationException>(() => _sut.SaveConfig(WithKey("plain")));

        _inner.DidNotReceive().SaveConfig(Arg.Any<AppConfig>());
    }

    [Fact]
    public void SaveConfig_ShouldForwardUnchanged_WhenThereIsNoKey()
    {
        var config = new AppConfig { Username = "SurfUser" };

        _sut.SaveConfig(config);

        _inner.Received(1).SaveConfig(config);
        _encryption.DidNotReceiveWithAnyArgs().Encrypt(default!);
    }
}
