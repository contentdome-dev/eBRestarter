using Microsoft.Win32;
using Shouldly;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Writes only below a unique HKCU sandbox key that the test deletes. Argument checks of the writing methods are
/// only tested where the unchecked call would still stay inside the sandbox; HKLM is only read.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsRegistryRepositoryMutationTests : IDisposable
{
    private const string WindowsVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    private readonly string _sandboxKey = $@"Software\eBRestarter_TestSandbox_{Guid.NewGuid():N}";
    private readonly string _unknownValueName = $"eBRestarter_Missing_{Guid.NewGuid():N}";
    private readonly AdapterWindowsRegistryRepository _sut = new();

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_sandboxKey, throwOnMissingSubKey: false);
    }

    [Fact]
    public void DeleteUserValue_ShouldThrowArgumentNullException_WhenTheNameIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.DeleteUserValue(_sandboxKey, null!));
    }

    [Fact]
    public void SetUserValue_ShouldThrowArgumentNullException_WhenTheNameIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.SetUserValue(_sandboxKey, null!, "value"));
        Registry.CurrentUser.OpenSubKey(_sandboxKey).ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetUserValue_ShouldThrowArgumentException_WhenTheSubKeyIsBlank(string subKey)
    {
        Should.Throw<ArgumentException>(() => _sut.GetUserValue(subKey, _unknownValueName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetUserValues_ShouldThrowArgumentException_WhenTheSubKeyIsBlank(string subKey)
    {
        Should.Throw<ArgumentException>(() => _sut.GetUserValues(subKey));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetSystemValue_ShouldThrowArgumentException_WhenTheSubKeyIsBlank(string subKey)
    {
        Should.Throw<ArgumentException>(() => _sut.GetSystemValue(subKey, _unknownValueName));
    }

    [Fact]
    public void GetUserValue_ShouldThrowArgumentNullException_WhenTheValueNameIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.GetUserValue(_sandboxKey, null!));
    }

    [Fact]
    public void GetSystemValue_ShouldThrowArgumentNullException_WhenTheValueNameIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.GetSystemValue(WindowsVersionKey, null!));
    }

    [Fact]
    public void GetUserValues_ShouldReturnEveryValueWithCaseInsensitiveNames()
    {
        _sut.SetUserValue(_sandboxKey, "First", "A");
        _sut.SetUserValue(_sandboxKey, "Second", 2);

        Dictionary<string, object> values = _sut.GetUserValues(_sandboxKey);

        values.Count.ShouldBe(2);
        values["FIRST"].ShouldBe("A");
        values["second"].ShouldBe(2);
    }
}
