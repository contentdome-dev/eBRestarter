using Shouldly;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Api;

[Trait("Category", "Mutation")]
public sealed class ApiRequestMutationTests
{
    [Fact]
    public void Constructor_ShouldStartWithoutUrlAndCredentials()
    {
        ApiRequest request = new();

        request.Url.ShouldBeEmpty();
        request.Username.ShouldBeNull();
        request.Password.ShouldBeNull();
        request.TimeoutSeconds.ShouldBe(60);
    }
}
