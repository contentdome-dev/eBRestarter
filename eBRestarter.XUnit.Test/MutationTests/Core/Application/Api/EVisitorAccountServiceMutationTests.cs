using NSubstitute;
using Shouldly;
using eBRestarter.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Application.Api.Ports.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;
using eBRestarter.Application.Api.BehavioralComponents.Services;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Api;

/// <summary>
/// Authentication and API are substitutes.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class EVisitorAccountServiceMutationTests
{
    private const string ApiKey = "secret-api-key";

    private readonly IOutboundPortApiAuthenticationProvider _authentication = Substitute.For<IOutboundPortApiAuthenticationProvider>();
    private readonly InMemoryAppConfigRepository _repository;
    private readonly EVisitorAccountService _sut;

    public EVisitorAccountServiceMutationTests()
    {
        _authentication.VerifyCredentialsAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(ApiCredentialsCheck.Valid);

        (eBRestarter.Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository? repository) = InMemoryAppConfigRepository.CreateStore();
        _repository = repository;
        _sut = new EVisitorAccountService(_authentication, Substitute.For<IOutboundPortEVisitorApiProvider>(), store);
    }

    [Theory]
    [InlineData("", ApiKey)]
    [InlineData("  ", ApiKey)]
    [InlineData("user", "")]
    [InlineData("user", "  ")]
    public async Task ActivateAsync_ShouldRejectMissingValuesWithoutVerifyingOrSaving(string username, string apiKey)
    {
        await Should.ThrowAsync<ArgumentException>(() => _sut.ActivateAsync(username, apiKey));

        await _authentication.DidNotReceiveWithAnyArgs().VerifyCredentialsAsync(default!, default!);
        _repository.SaveCount.ShouldBe(0);
    }
}
