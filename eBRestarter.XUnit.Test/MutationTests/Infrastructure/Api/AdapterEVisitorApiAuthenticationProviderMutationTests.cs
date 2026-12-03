using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.Adapters.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Api;

[Trait("Category", "Mutation")]
public sealed class AdapterEVisitorApiAuthenticationProviderMutationTests
{
    private readonly IRestClient _restClient = Substitute.For<IRestClient>();

    [Fact]
    public async Task VerifyCredentialsAsync_ShouldThrowArgumentNullException_WhenTheUsernameIsNull()
    {
        var sut = new AdapterEVisitorApiAuthenticationProvider(_restClient);

        await Should.ThrowAsync<ArgumentNullException>(() => sut.VerifyCredentialsAsync(null!, "api-key"));
        await _restClient.DidNotReceiveWithAnyArgs().ExecuteGetAsync(default!, default);
    }

    [Fact]
    public async Task VerifyCredentialsAsync_ShouldThrowArgumentNullException_WhenTheApiKeyIsNull()
    {
        var sut = new AdapterEVisitorApiAuthenticationProvider(_restClient);

        await Should.ThrowAsync<ArgumentNullException>(() => sut.VerifyCredentialsAsync("surfer", null!));
        await _restClient.DidNotReceiveWithAnyArgs().ExecuteGetAsync(default!, default);
    }

    [Fact]
    public async Task VerifyCredentialsAsync_ShouldTreatASuccessfulResponseAsValid_EvenWithAnUnauthorizedStatusCode()
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.HttpRE401 });
        var sut = new AdapterEVisitorApiAuthenticationProvider(_restClient);

        var result = await sut.VerifyCredentialsAsync("surfer", "api-key");

        result.ShouldBe(ApiCredentialsCheck.Valid);
    }
}
