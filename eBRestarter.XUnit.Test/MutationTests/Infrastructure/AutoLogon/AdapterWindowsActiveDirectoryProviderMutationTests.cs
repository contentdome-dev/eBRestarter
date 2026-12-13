using System.DirectoryServices.AccountManagement;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.AutoLogon;

/// <summary>
/// The directory is a substitute: no Windows credential is ever validated, so no account can be locked.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsActiveDirectoryProviderMutationTests
{
    private const string Password = "secret-password";
    private const string Username = "SurfUser";

    private readonly IPrincipalContextWrapper _principalContext = Substitute.For<IPrincipalContextWrapper>();
    private readonly AdapterWindowsActiveDirectoryProvider _sut;

    public AdapterWindowsActiveDirectoryProviderMutationTests()
    {
        _sut = new AdapterWindowsActiveDirectoryProvider(_principalContext);
    }

    public static TheoryData<DirectoryContextScope, ContextType> ContextTypes => new()
    {
        { DirectoryContextScope.Machine, ContextType.Machine },
        { DirectoryContextScope.Domain, ContextType.Domain },
        { DirectoryContextScope.ApplicationDirectory, ContextType.ApplicationDirectory },
        { (DirectoryContextScope)42, ContextType.Machine },
    };

    [Theory]
    [MemberData(nameof(ContextTypes))]
    public void ValidateCredentials_ShouldAskTheDirectoryOfTheScope(DirectoryContextScope scope, ContextType expected)
    {
        _sut.ValidateCredentials(scope, "CORP", Username, Password);

        _principalContext.Received(1).ValidateCredentials(expected, "CORP", Username, Password);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateCredentials_ShouldUseTheDefaultDomainOfTheDirectory_WhenNoDomainIsGiven(string? domain)
    {
        _sut.ValidateCredentials(DirectoryContextScope.Domain, domain!, Username, Password);

        _principalContext.Received(1).ValidateCredentials(ContextType.Domain, null, Username, Password);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValidateCredentials_ShouldReturnTheAnswerOfTheDirectory(bool valid)
    {
        _principalContext.ValidateCredentials(ContextType.Machine, "PC-01", Username, Password).Returns(valid);

        _sut.ValidateCredentials(DirectoryContextScope.Machine, "PC-01", Username, Password).ShouldBe(valid);
    }

    [Fact]
    public void ValidateCredentials_ShouldThrowArgumentNullException_WithoutAskingTheDirectory_WhenTheUsernameIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.ValidateCredentials(DirectoryContextScope.Machine, "CORP", null!, Password));

        _principalContext.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void ValidateCredentials_ShouldThrowArgumentNullException_WithoutAskingTheDirectory_WhenThePasswordIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.ValidateCredentials(DirectoryContextScope.Machine, "CORP", Username, null!));

        _principalContext.ReceivedCalls().ShouldBeEmpty();
    }
}
