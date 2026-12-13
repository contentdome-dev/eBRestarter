using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Settings;

[Trait("Category", "Mutation")]
public sealed class AdapterEncryptedEVisitorConfigRepositoryDecoratorMutationTests
{
    private readonly IOutboundPortEncryption _encryption = Substitute.For<IOutboundPortEncryption>();
    private readonly IOutboundPortEVisitorConfigRepository _inner = Substitute.For<IOutboundPortEVisitorConfigRepository>();

    [Fact]
    public void LoadConfig_ShouldNotDecrypt_WhenNoKeyIsStored()
    {
        AppConfig stored = new() { Username = "SurfUser" };
        _inner.LoadConfig().Returns(stored);

        AppConfig config = CreateSut().LoadConfig();

        config.ShouldBe(stored);
        _encryption.DidNotReceiveWithAnyArgs().Decrypt(default!);
    }

    [Fact]
    public void SaveConfig_ShouldThrowArgumentNullException_WhenTheConfigIsNull()
    {
        Should.Throw<ArgumentNullException>(() => CreateSut().SaveConfig(null!));
        _inner.DidNotReceiveWithAnyArgs().SaveConfig(default!);
    }

    private AdapterEncryptedEVisitorConfigRepositoryDecorator CreateSut() =>
        new(_inner, _encryption, NullLogger<AdapterEncryptedEVisitorConfigRepositoryDecorator>.Instance);

    private static AppConfig WithCredentials(string username, string apiKey) =>
        new() { Settings = new GeneralSettings().WithApiCredentials(username, apiKey) };

    [Fact]
    public void SaveConfig_ShouldKeepAKeyThatCouldNotBeDecrypted_WhenAnotherSettingChanges()
    {
        _inner.LoadConfig().Returns(WithCredentials("SurfUser", "cipher-of-another-user"));
        _encryption.Decrypt("cipher-of-another-user").Returns(string.Empty);
        AdapterEncryptedEVisitorConfigRepositoryDecorator sut = CreateSut();

        AppConfig loaded = sut.LoadConfig();
        sut.SaveConfig(loaded with { Username = "Changed" });

        loaded.Settings.ApiKey.ShouldBeEmpty();
        _inner.ReceivedWithAnyArgs(1).SaveConfig(default!);
        _inner.Received(1).SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == "cipher-of-another-user" && config.Username == "Changed"));
        _encryption.DidNotReceiveWithAnyArgs().Encrypt(default!);
    }

    [Fact]
    public void SaveConfig_ShouldKeepAKeyWhoseDecryptionFailed()
    {
        _inner.LoadConfig().Returns(WithCredentials("SurfUser", "cipher"));
        _encryption.Decrypt("cipher").Returns(_ => throw new InvalidOperationException("broken"));
        AdapterEncryptedEVisitorConfigRepositoryDecorator sut = CreateSut();

        sut.SaveConfig(sut.LoadConfig());

        _inner.Received(1).SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == "cipher"));
    }

    [Fact]
    public void SaveConfig_ShouldDropTheUnreadableKey_WhenTheCredentialsAreRemoved()
    {
        _inner.LoadConfig().Returns(WithCredentials("SurfUser", "cipher"));
        _encryption.Decrypt("cipher").Returns(string.Empty);
        AdapterEncryptedEVisitorConfigRepositoryDecorator sut = CreateSut();
        AppConfig loaded = sut.LoadConfig();

        sut.SaveConfig(loaded with { Settings = loaded.Settings.WithoutApiCredentials() });
        sut.SaveConfig(loaded);

        _inner.Received(1).SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == string.Empty && config.Settings.ApiUsername == string.Empty));
        _inner.Received(1).SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == string.Empty && config.Settings.ApiUsername == "SurfUser"));
    }

    [Fact]
    public void SaveConfig_ShouldReplaceTheUnreadableKey_WhenANewKeyIsEntered()
    {
        _inner.LoadConfig().Returns(WithCredentials("SurfUser", "old-cipher"));
        _encryption.Decrypt("old-cipher").Returns(string.Empty);
        _encryption.Encrypt("new-key").Returns("new-cipher");
        AdapterEncryptedEVisitorConfigRepositoryDecorator sut = CreateSut();
        AppConfig loaded = sut.LoadConfig();

        sut.SaveConfig(loaded with { Settings = loaded.Settings.WithApiCredentials("SurfUser", "new-key") });
        sut.SaveConfig(loaded with { Settings = loaded.Settings with { ApiKey = string.Empty } });

        _inner.Received(1).SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == "new-cipher"));
        _inner.DidNotReceive().SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == "old-cipher"));
    }

    [Fact]
    public void LoadConfig_ShouldForgetAnUnreadableKey_WhenTheNextLoadCanReadIt()
    {
        _inner.LoadConfig().Returns(WithCredentials("SurfUser", "cipher"), WithCredentials("SurfUser", "good-cipher"));
        _encryption.Decrypt("cipher").Returns(string.Empty);
        _encryption.Decrypt("good-cipher").Returns("key");
        AdapterEncryptedEVisitorConfigRepositoryDecorator sut = CreateSut();
        sut.LoadConfig();
        AppConfig second = sut.LoadConfig();

        sut.SaveConfig(second with { Settings = second.Settings with { ApiKey = string.Empty } });

        _inner.Received(1).SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == string.Empty));
        _inner.DidNotReceive().SaveConfig(Arg.Is<AppConfig>(config => config.Settings.ApiKey == "cipher"));
    }
}
