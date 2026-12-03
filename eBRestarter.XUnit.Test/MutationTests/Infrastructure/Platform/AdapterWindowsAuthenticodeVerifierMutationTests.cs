using Microsoft.Extensions.Logging.Testing;
using Shouldly;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Only verifies unsigned files in a unique temporary folder; WinVerifyTrust reads the file and changes nothing.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsAuthenticodeVerifierMutationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"eB_Mutation_Signature_{Guid.NewGuid():N}");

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
    public void IsTrustedPublisher_ShouldRejectAnUnsignedFile()
    {
        string unsignedFile = Path.Combine(_directory, "unsigned.bin");
        File.WriteAllBytes(unsignedFile, [0x4D, 0x5A, 0x00, 0x01]);

        new AdapterWindowsAuthenticodeVerifier(new FakeLogger<AdapterWindowsAuthenticodeVerifier>()).IsTrustedPublisher(unsignedFile).ShouldBeFalse();
    }

    [Fact]
    public void IsTrustedPublisher_ShouldRejectAMissingFile()
    {
        new AdapterWindowsAuthenticodeVerifier(new FakeLogger<AdapterWindowsAuthenticodeVerifier>()).IsTrustedPublisher(Path.Combine(_directory, "missing.bin")).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsTrustedPublisher_ShouldThrowArgumentException_WhenThePathIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => new AdapterWindowsAuthenticodeVerifier(new FakeLogger<AdapterWindowsAuthenticodeVerifier>()).IsTrustedPublisher(path!));
    }
}
