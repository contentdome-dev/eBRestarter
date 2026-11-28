using System.Text;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Api.BehavioralComponents.Services;
using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Api.Ports.Outbound;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Api;

[Trait("Category", "Unit")]
public sealed class EVisitorAccountServiceTests
{
    private readonly IOutboundPortApiAuthenticationProvider _authentication = Substitute.For<IOutboundPortApiAuthenticationProvider>();
    private readonly IOutboundPortEVisitorApiProvider _api = Substitute.For<IOutboundPortEVisitorApiProvider>();
    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();

    private (EVisitorAccountService Sut, InMemoryAppConfigRepository Repository) Create(AppConfig? config = null)
    {
        var (store, repository) = InMemoryAppConfigRepository.CreateStore(config);
        return (new EVisitorAccountService(_authentication, _api, _fileSystem, store), repository);
    }

    [Fact]
    public void Credentials_ShouldBeNull_WhenTheApiIsNotActivated()
    {
        var (sut, _) = Create();

        sut.Credentials.ShouldBeNull();
    }

    [Fact]
    public async Task ActivateAsync_ShouldStoreTheCredentials_WhenTheyAreValid()
    {
        _authentication.VerifyCredentialsAsync("user", "key").Returns(ApiCredentialsCheck.Valid);
        var (sut, repository) = Create();

        var check = await sut.ActivateAsync("user", "key");

        check.ShouldBe(ApiCredentialsCheck.Valid);
        repository.Stored.Settings.ApiUsername.ShouldBe("user");
        repository.Stored.Settings.ApiKey.ShouldBe("key");
        sut.Credentials.ShouldBe(new ApiCredentials("user", "key"));
    }

    [Theory]
    [InlineData(ApiCredentialsCheck.InvalidCredentials)]
    [InlineData(ApiCredentialsCheck.ConnectionFailed)]
    public async Task ActivateAsync_ShouldNotStoreTheCredentials_WhenTheCheckFails(ApiCredentialsCheck failure)
    {
        _authentication.VerifyCredentialsAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(failure);
        var (sut, repository) = Create();

        var check = await sut.ActivateAsync("user", "wrong");

        check.ShouldBe(failure);
        repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void RemoveCredentials_ShouldClearOnlyTheCredentials()
    {
        var (sut, repository) = Create(new AppConfig
        {
            Username = "HauptUser",
            Settings = new GeneralSettings { Theme = "Dark", Language = 1, ApiUsername = "api", ApiKey = "secret" },
        });

        sut.RemoveCredentials();

        repository.Stored.Settings.ApiUsername.ShouldBeEmpty();
        repository.Stored.Settings.ApiKey.ShouldBeEmpty();
        repository.Stored.Username.ShouldBe("HauptUser");
        repository.Stored.Settings.Theme.ShouldBe("Dark");
        repository.Stored.Settings.Language.ShouldBe(1);
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldNotCallTheApi_WithoutCredentials()
    {
        var (sut, _) = Create();

        var earnings = await sut.RetrieveEarningsAsync();

        earnings.ShouldBeNull();
        await _api.DidNotReceiveWithAnyArgs().RetrieveEarningsAsync(default!);
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldPassTheStoredCredentials()
    {
        var (sut, _) = Create(new AppConfig { Settings = new GeneralSettings { ApiUsername = "api", ApiKey = "secret" } });

        await sut.RetrieveEarningsAsync();

        await _api.Received(1).RetrieveEarningsAsync(new ApiCredentials("api", "secret"));
    }

    [Fact]
    public void ReadLegacyCredentialsFile_ShouldReadUsernameAndKey()
    {
        var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write("legacyUser");
            writer.Write("legacyKey");
        }

        buffer.Position = 0;
        _fileSystem.OpenRead("legacy.dat").Returns(buffer);
        var (sut, _) = Create();

        var credentials = sut.ReadLegacyCredentialsFile("legacy.dat");

        credentials.ShouldBe(new ApiCredentials("legacyUser", "legacyKey"));
    }

    [Fact]
    public void ReadLegacyCredentialsFile_ShouldThrowIOException_ForTruncatedFiles()
    {
        _fileSystem.OpenRead("broken.dat").Returns(new MemoryStream([1, 2]));
        var (sut, _) = Create();

        Should.Throw<IOException>(() => sut.ReadLegacyCredentialsFile("broken.dat"));
    }

    [Fact]
    public void ApiCredentials_ToString_ShouldNotContainTheKey()
    {
        new ApiCredentials("user", "secret").ToString().ShouldNotContain("secret");
    }
}
