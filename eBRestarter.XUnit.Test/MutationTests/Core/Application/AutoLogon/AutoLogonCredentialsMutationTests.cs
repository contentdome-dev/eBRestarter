using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.AutoLogon;

[Trait("Category", "Mutation")]
public sealed class AutoLogonCredentialsMutationTests
{
    [Fact]
    public void ToString_ShouldHideThePassword()
    {
        string text = new AutoLogonCredentials("user", "WORKGROUP", "S3cret!").ToString();

        text.ShouldBe("AutoLogonCredentials { Username = user, Domain = WORKGROUP, Password = ***** }");
        text.ShouldNotContain("S3cret!");
    }
}
