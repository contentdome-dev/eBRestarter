using Shouldly;
using eBRestarter.Core.Domain.Policies;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class EVisitorUsernamePolicyMutationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void IsValid_ShouldReturnFalse_WhenTheUsernameIsMissing(string? username)
    {
        EVisitorUsernamePolicy.IsValid(username).ShouldBeFalse();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(63, true)]
    [InlineData(64, true)]
    [InlineData(65, false)]
    [InlineData(200, false)]
    public void IsValid_ShouldAcceptAtMost64Characters(int length, bool expected)
    {
        EVisitorUsernamePolicy.IsValid(new string('a', length)).ShouldBe(expected);
    }

    [Theory]
    [InlineData("TestUser")]
    [InlineData("max.mustermann")]
    [InlineData("user-name_01")]
    [InlineData("A.B-C_9")]
    public void IsValid_ShouldReturnTrue_WhenTheUsernameContainsOnlyAllowedCharacters(string username)
    {
        EVisitorUsernamePolicy.IsValid(username).ShouldBeTrue();
    }

    [Theory]
    [InlineData("user name")]
    [InlineData(" user")]
    [InlineData("user@example")]
    [InlineData("Müller")]
    [InlineData("user/../admin")]
    [InlineData("user?x=1")]
    [InlineData("user\n")]
    public void IsValid_ShouldReturnFalse_WhenTheUsernameContainsOtherCharacters(string username)
    {
        EVisitorUsernamePolicy.IsValid(username).ShouldBeFalse();
    }
}
