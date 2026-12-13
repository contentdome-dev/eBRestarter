using Shouldly;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Api;

[Trait("Category", "Mutation")]
public sealed class ApiCredentialsMutationTests
{
    [Fact]
    public void ToString_ShouldShowTheUsernameButNotTheApiKey()
    {
        string text = new ApiCredentials("user", "secret-api-key").ToString();

        text.ShouldBe("ApiCredentials { Username = user }");
        text.ShouldNotContain("secret-api-key");
    }
}
