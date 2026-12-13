using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.AutoLogon;

[Trait("Category", "Mutation")]
public sealed class ConfigureAutoLogonRequestMutationTests
{
    [Fact]
    public void ToString_ShouldListTheOptionsButHideThePassword()
    {
        ConfigureAutoLogonRequest request = new(
            IsDeactivateAction: false,
            DisablePasswordlessMode: true,
            RestorePasswordlessMode: false,
            Username: "user",
            Domain: "WORKGROUP",
            Password: "S3cret!");

        string text = request.ToString();

        text.ShouldBe("ConfigureAutoLogonRequest { IsDeactivateAction = False, DisablePasswordlessMode = True, "
            + "RestorePasswordlessMode = False, Username = user, Domain = WORKGROUP, Password = ***** }");
        text.ShouldNotContain("S3cret!");
    }
}
