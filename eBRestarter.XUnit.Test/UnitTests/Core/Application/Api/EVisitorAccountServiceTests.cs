using NSubstitute;
using Shouldly;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Application.Api.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.XUnit.Test.Shared.TestDoubles;
using eBRestarter.Application.Api.BehavioralComponents.Services;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Api;

[Trait("Category", "Unit")]
public sealed class EVisitorAccountServiceTests
{
    private readonly IOutboundPortApiAuthenticationProvider _authentication = Substitute.For<IOutboundPortApiAuthenticationProvider>();
    private readonly IOutboundPortEVisitorApiProvider _api = Substitute.For<IOutboundPortEVisitorApiProvider>();

    private (EVisitorAccountService Sut, InMemoryAppConfigRepository Repository) Create(AppConfig? config = null)
    {
        (eBRestarter.Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository? repository) = InMemoryAppConfigRepository.CreateStore(config);
        return (new EVisitorAccountService(_authentication, _api, store), repository);
    }

    [Fact]
    public void Credentials_ShouldBeNull_WhenTheApiIsNotActivated()
    {
        (EVisitorAccountService? sut, InMemoryAppConfigRepository _) = Create();

        sut.Credentials.ShouldBeNull();
    }

    [Fact]
    public async Task ActivateAsync_ShouldStoreTheCredentials_WhenTheyAreValid()
    {
        _authentication.VerifyCredentialsAsync("user", "key").Returns(ApiCredentialsCheck.Valid);
        (EVisitorAccountService? sut, InMemoryAppConfigRepository? repository) = Create();

        ApiCredentialsCheck check = await sut.ActivateAsync("user", "key");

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
        (EVisitorAccountService? sut, InMemoryAppConfigRepository? repository) = Create();

        ApiCredentialsCheck check = await sut.ActivateAsync("user", "wrong");

        check.ShouldBe(failure);
        repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void RemoveCredentials_ShouldClearOnlyTheCredentials()
    {
        (EVisitorAccountService? sut, InMemoryAppConfigRepository? repository) = Create(new AppConfig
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
        (EVisitorAccountService? sut, InMemoryAppConfigRepository _) = Create();

        EarningsData? earnings = await sut.RetrieveEarningsAsync();

        earnings.ShouldBeNull();
        await _api.DidNotReceiveWithAnyArgs().RetrieveEarningsAsync(default!);
    }

    [Fact]
    public async Task RetrieveEarningsAsync_ShouldPassTheStoredCredentials()
    {
        (EVisitorAccountService? sut, InMemoryAppConfigRepository _) = Create(new AppConfig { Settings = new GeneralSettings { ApiUsername = "api", ApiKey = "secret" } });

        await sut.RetrieveEarningsAsync();

        await _api.Received(1).RetrieveEarningsAsync(new ApiCredentials("api", "secret"));
    }

    [Fact]
    public void ApiCredentials_ToString_ShouldNotContainTheKey()
    {
        new ApiCredentials("user", "secret").ToString().ShouldNotContain("secret");
    }
}
