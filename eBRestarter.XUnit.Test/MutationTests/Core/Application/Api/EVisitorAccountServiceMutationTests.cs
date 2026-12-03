using System.Text;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Api.BehavioralComponents.Services;
using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Api.Ports.Outbound;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Api;

/// <summary>
/// Authentication, API and file system are substitutes; the legacy credentials file is an in-memory stream.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class EVisitorAccountServiceMutationTests
{
    private const string ApiKey = "secret-api-key";
    private const string LegacyFile = @"C:\Legacy\credentials.dat";

    private readonly IOutboundPortApiAuthenticationProvider _authentication = Substitute.For<IOutboundPortApiAuthenticationProvider>();
    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();
    private readonly InMemoryAppConfigRepository _repository;
    private readonly EVisitorAccountService _sut;

    public EVisitorAccountServiceMutationTests()
    {
        _authentication.VerifyCredentialsAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(ApiCredentialsCheck.Valid);

        var (store, repository) = InMemoryAppConfigRepository.CreateStore();
        _repository = repository;
        _sut = new EVisitorAccountService(_authentication, Substitute.For<IOutboundPortEVisitorApiProvider>(), _fileSystem, store);
    }

    private static MemoryStream LegacyFileContent(params string[] values)
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            foreach (var value in values)
            {
                writer.Write(value);
            }
        }

        stream.Position = 0;
        return stream;
    }

    [Theory]
    [InlineData("", ApiKey)]
    [InlineData("  ", ApiKey)]
    [InlineData("user", "")]
    [InlineData("user", "  ")]
    public async Task ActivateAsync_ShouldRejectMissingValuesWithoutVerifyingOrSaving(string username, string apiKey)
    {
        await Should.ThrowAsync<ArgumentException>(() => _sut.ActivateAsync(username, apiKey));

        await _authentication.DidNotReceiveWithAnyArgs().VerifyCredentialsAsync(default!, default!);
        _repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void ReadLegacyCredentialsFile_ShouldReturnUsernameAndKeyFromTheFile()
    {
        _fileSystem.OpenRead(LegacyFile).Returns(_ => LegacyFileContent("user", ApiKey));

        var credentials = _sut.ReadLegacyCredentialsFile(LegacyFile);

        credentials.ShouldBe(new ApiCredentials("user", ApiKey));
    }

    [Fact]
    public void ReadLegacyCredentialsFile_ShouldReportAnUnexpectedFormat_WhenTheFileIsTooShort()
    {
        _fileSystem.OpenRead(LegacyFile).Returns(_ => LegacyFileContent("user"));

        var exception = Should.Throw<IOException>(() => _sut.ReadLegacyCredentialsFile(LegacyFile));

        exception.InnerException.ShouldBeOfType<EndOfStreamException>();
        exception.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ReadLegacyCredentialsFile_ShouldRejectAMissingPathWithoutOpeningAFile(string filePath)
    {
        Should.Throw<ArgumentException>(() => _sut.ReadLegacyCredentialsFile(filePath));

        _fileSystem.DidNotReceiveWithAnyArgs().OpenRead(default!);
    }
}
