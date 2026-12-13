using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// WinVerifyTrust is mostly a substitute. The real <see cref="WinTrustWrapper"/> only verifies unsigned files in a unique
/// temporary folder; WinVerifyTrust reads the file and changes nothing.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsAuthenticodeVerifierMutationTests : IDisposable
{
    private const string FilePath = @"C:\Apps\eBRestarter-Setup.exe";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"eB_Mutation_Signature_{Guid.NewGuid():N}");
    private readonly FakeLogger<AdapterWindowsAuthenticodeVerifier> _logger = new();
    private readonly IWinTrustWrapper _winTrust = Substitute.For<IWinTrustWrapper>();

    public AdapterWindowsAuthenticodeVerifierMutationTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void IsTrustedPublisher_ShouldTrustTheFile_WhenWinVerifyTrustSucceeds()
    {
        _winTrust.VerifyFileSignature(FilePath).Returns(0);

        CreateSut().IsTrustedPublisher(FilePath).ShouldBeTrue();

        _logger.Collector.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(unchecked((int)0x800B0100), "800B0100")]
    [InlineData(1, "00000001")]
    [InlineData(-1, "FFFFFFFF")]
    public void IsTrustedPublisher_ShouldRejectTheFileAndLogTheStatus_WhenWinVerifyTrustFails(int status, string hexStatus)
    {
        _winTrust.VerifyFileSignature(FilePath).Returns(status);

        CreateSut().IsTrustedPublisher(FilePath).ShouldBeFalse();

        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.Security.SignatureVerificationRejected);
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Message.ShouldContain(FilePath);
        entry.Message.ShouldContain($"0x{hexStatus}");
    }

    [Fact]
    public void IsTrustedPublisher_ShouldRejectTheFileAndLogTheError_WhenTheVerificationThrows()
    {
        InvalidOperationException failure = new("WinVerifyTrust failed");
        _winTrust.VerifyFileSignature(FilePath).Throws(failure);

        CreateSut().IsTrustedPublisher(FilePath).ShouldBeFalse();

        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.Security.SignatureVerificationErrored);
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Exception.ShouldBeSameAs(failure);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsTrustedPublisher_ShouldThrowArgumentException_WithoutVerifying_WhenThePathIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => CreateSut().IsTrustedPublisher(path!));

        _winTrust.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void IsTrustedPublisher_ShouldRejectAnUnsignedFile_WithTheRealWinVerifyTrust()
    {
        string unsignedFile = Path.Combine(_directory, "unsigned.bin");
        File.WriteAllBytes(unsignedFile, [0x4D, 0x5A, 0x00, 0x01]);

        new AdapterWindowsAuthenticodeVerifier(_logger, new WinTrustWrapper()).IsTrustedPublisher(unsignedFile).ShouldBeFalse();
    }

    [Fact]
    public void IsTrustedPublisher_ShouldRejectAMissingFile_WithTheRealWinVerifyTrust()
    {
        new AdapterWindowsAuthenticodeVerifier(_logger, new WinTrustWrapper()).IsTrustedPublisher(Path.Combine(_directory, "missing.bin")).ShouldBeFalse();
    }

    private AdapterWindowsAuthenticodeVerifier CreateSut() => new(_logger, _winTrust);
}
