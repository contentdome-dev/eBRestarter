using NSubstitute;
using Shouldly;
using System;
using System.DirectoryServices.AccountManagement;
using Xunit;
using NSubstitute.ExceptionExtensions;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Enums;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Exceptions;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Adapters.Authentication
{
    [Trait("Category", "Unit")]
    public class WindowsCredentialValidationProviderTests
    {
        [Fact]
        public void ValidateCredentials_ShouldUseMachineContext_WhenDomainIsLocalComputer()
        {
            IOutboundPortActiveDirectoryProvider mockAdService = Substitute.For<IOutboundPortActiveDirectoryProvider>();

            mockAdService
                .ValidateCredentials(Arg.Any<DirectoryContextScope>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
                .Returns(true);

            AdapterWindowsCredentialValidationProvider useCase = new(
                mockAdService,
                new FakeLogger<AdapterWindowsCredentialValidationProvider>());

            string localMachineName = Environment.MachineName;

            bool result = useCase.ValidateCredentials("TestUser", localMachineName, "Password123");

            result.ShouldBeTrue();

            mockAdService.Received(1).ValidateCredentials(
                DirectoryContextScope.Machine,
                localMachineName,
                "TestUser",
                "Password123");
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void ValidateCredentials_ShouldUseMachineContext_WhenDomainIsEmpty(string domain)
        {
            IOutboundPortActiveDirectoryProvider mockAdService = Substitute.For<IOutboundPortActiveDirectoryProvider>();
            mockAdService
                .ValidateCredentials(DirectoryContextScope.Machine, domain, "TestUser", "Password123")
                .Returns(true);

            AdapterWindowsCredentialValidationProvider useCase = new(
                mockAdService,
                new FakeLogger<AdapterWindowsCredentialValidationProvider>());

            useCase.ValidateCredentials("TestUser", domain, "Password123").ShouldBeTrue();
        }

        [Fact]
        public void ValidateCredentials_ShouldUseDomainContext_WhenDomainIsDifferentFromMachineName()
        {
            IOutboundPortActiveDirectoryProvider mockAdService = Substitute.For<IOutboundPortActiveDirectoryProvider>();
            mockAdService
                .ValidateCredentials(Arg.Any<DirectoryContextScope>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
                .Returns(true);

            AdapterWindowsCredentialValidationProvider useCase = new(
                mockAdService,
                new FakeLogger<AdapterWindowsCredentialValidationProvider>());

            string someDomain = "FIRMEN_DOMAIN_ABC";

            bool result = useCase.ValidateCredentials("TestUser", someDomain, "Password123");

            result.ShouldBeTrue();

            mockAdService.Received(1).ValidateCredentials(
                DirectoryContextScope.Domain,
                someDomain,
                "TestUser",
                "Password123");
        }

        [Fact]
        public void ValidateCredentials_ShouldReportAnUnreachableDomainController_WhenServerIsDown()
        {
            IOutboundPortActiveDirectoryProvider mockAdService = Substitute.For<IOutboundPortActiveDirectoryProvider>();

            mockAdService
                .ValidateCredentials(Arg.Any<DirectoryContextScope>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
                .Throws(new PrincipalServerDownException());

            AdapterWindowsCredentialValidationProvider useCase = new(
                mockAdService,
                new FakeLogger<AdapterWindowsCredentialValidationProvider>());

            DomainControllerUnreachableException exception = Should.Throw<DomainControllerUnreachableException>(() =>
            {
                useCase.ValidateCredentials("TestUser", "DOMAIN", "Password");
            });

            exception.Message.ShouldBe("PrincipalServerDown");
            exception.InnerException.ShouldBeOfType<PrincipalServerDownException>();
        }

        [Fact]
        public void ValidateCredentials_ShouldReturnFalse_OnAnyOtherException()
        {
            IOutboundPortActiveDirectoryProvider mockAdService = Substitute.For<IOutboundPortActiveDirectoryProvider>();

            mockAdService
                .ValidateCredentials(Arg.Any<DirectoryContextScope>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
                .Throws(new Exception("Unexpected error in Windows subsystem"));

            AdapterWindowsCredentialValidationProvider useCase = new(
                mockAdService,
                new FakeLogger<AdapterWindowsCredentialValidationProvider>());

            bool result = useCase.ValidateCredentials("TestUser", "DOMAIN", "Password");

            result.ShouldBeFalse();
        }
    }
}
