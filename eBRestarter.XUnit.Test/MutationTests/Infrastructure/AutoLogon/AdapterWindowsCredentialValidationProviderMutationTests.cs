using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.AutoLogon;

/// <summary>
/// The directory port is a substitute: no Windows credential is ever validated, so no account can be locked.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsCredentialValidationProviderMutationTests
{
    private readonly IOutboundPortActiveDirectoryProvider _directory = Substitute.For<IOutboundPortActiveDirectoryProvider>();

    [Fact]
    public void ValidateCredentials_ShouldThrowArgumentNullException_WhenTheUsernameIsNull()
    {
        Should.Throw<ArgumentNullException>(() => CreateSut().ValidateCredentials(null!, "DOMAIN", "secret"));
        _directory.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void ValidateCredentials_ShouldThrowArgumentNullException_WhenThePasswordIsNull()
    {
        Should.Throw<ArgumentNullException>(() => CreateSut().ValidateCredentials("user", "DOMAIN", null!));
        _directory.ReceivedCalls().ShouldBeEmpty();
    }

    private AdapterWindowsCredentialValidationProvider CreateSut() =>
        new(_directory, new FakeLogger<AdapterWindowsCredentialValidationProvider>());
}
