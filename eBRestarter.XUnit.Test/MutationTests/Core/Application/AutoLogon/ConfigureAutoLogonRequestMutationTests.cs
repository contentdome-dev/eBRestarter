using Shouldly;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.AutoLogon;

[Trait("Category", "Mutation")]
public sealed class ConfigureAutoLogonRequestMutationTests
{
    [Fact]
    public void ToString_ShouldListTheOptionsButHideThePassword()
    {
        var request = new ConfigureAutoLogonRequest(
            IsDeactivateAction: false,
            DisablePasswordlessMode: true,
            RestorePasswordlessMode: false,
            Username: "user",
            Domain: "WORKGROUP",
            Password: "S3cret!");

        var text = request.ToString();

        text.ShouldBe("ConfigureAutoLogonRequest { IsDeactivateAction = False, DisablePasswordlessMode = True, "
            + "RestorePasswordlessMode = False, Username = user, Domain = WORKGROUP, Password = ***** }");
        text.ShouldNotContain("S3cret!");
    }
}
