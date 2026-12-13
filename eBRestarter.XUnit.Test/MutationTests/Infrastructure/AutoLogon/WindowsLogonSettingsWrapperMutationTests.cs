using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using NSubstitute;
using Shouldly;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers;
using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.AutoLogon;

/// <summary>
/// The registry root is a unique sandbox key below HKCU\Software that the test creates and deletes; the Winlogon and
/// passwordless keys are sub keys of it. The LSA secrets are a substitute. Nothing is written to HKLM or the LSA.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class WindowsLogonSettingsWrapperMutationTests : IDisposable
{
    private const string PasswordLessPath = @"PasswordLess\Device";
    private const string PasswordLessValueName = "DevicePasswordLessBuildVersion";
    private const string WinlogonPath = "Winlogon";

    private readonly ILsaSecretWrapper _lsaSecrets = Substitute.For<ILsaSecretWrapper>();
    private readonly List<string> _readOnlyKeys = [];
    private readonly RegistryKey _sandbox;
    private readonly string _sandboxPath = $@"Software\eBRestarter_TestSandbox_{Guid.NewGuid():N}";

    public WindowsLogonSettingsWrapperMutationTests()
    {
        _sandbox = Registry.CurrentUser.CreateSubKey(_sandboxPath, writable: true);
    }

    public void Dispose()
    {
        try
        {
            // A read-only key cannot be opened for writing, which DeleteSubKeyTree needs; DeleteSubKey only needs the delete right.
            foreach (string path in _readOnlyKeys)
            {
                _sandbox.DeleteSubKey(path, throwOnMissingSubKey: false);
            }
        }
        finally
        {
            _sandbox.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(_sandboxPath, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void GetWinlogonValue_ShouldReadTheValue_WithoutWriteAccess()
    {
        CreateReadOnlyKey(WinlogonPath, "AutoAdminLogon", "1");

        CreateSut().GetWinlogonValue("AutoAdminLogon").ShouldBe("1");
    }

    [Fact]
    public void GetWinlogonValue_ShouldBeNull_WhenTheKeyOrTheValueIsMissing()
    {
        WindowsLogonSettingsWrapper sut = CreateSut();

        sut.GetWinlogonValue("AutoAdminLogon").ShouldBeNull();

        _sandbox.CreateSubKey(WinlogonPath).Dispose();
        sut.GetWinlogonValue("AutoAdminLogon").ShouldBeNull();
    }

    [Fact]
    public void SetWinlogonValue_ShouldWriteAString()
    {
        _sandbox.CreateSubKey(WinlogonPath).Dispose();

        CreateSut().SetWinlogonValue("DefaultUserName", "SurfUser");

        using RegistryKey key = _sandbox.OpenSubKey(WinlogonPath)!;
        key.GetValue("DefaultUserName").ShouldBe("SurfUser");
        key.GetValueKind("DefaultUserName").ShouldBe(RegistryValueKind.String);
    }

    [Fact]
    public void SetWinlogonValue_ShouldThrowInvalidOperationException_WithoutCreatingTheKey_WhenTheKeyIsMissing()
    {
        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => CreateSut().SetWinlogonValue("DefaultUserName", "SurfUser"));

        exception.Message.ShouldBe("Winlogon Registry Key not found.");
        _sandbox.GetSubKeyNames().ShouldBeEmpty();
    }

    [Fact]
    public void DeleteWinlogonValue_ShouldRemoveTheValue_AndIgnoreAMissingValue()
    {
        using (RegistryKey key = _sandbox.CreateSubKey(WinlogonPath))
        {
            key.SetValue("DefaultPassword", "plain");
            key.SetValue("DefaultUserName", "SurfUser");
        }

        WindowsLogonSettingsWrapper sut = CreateSut();
        sut.DeleteWinlogonValue("DefaultPassword");
        sut.DeleteWinlogonValue("DefaultPassword");

        using RegistryKey winlogon = _sandbox.OpenSubKey(WinlogonPath)!;
        winlogon.GetValueNames().ShouldBe(new[] { "DefaultUserName" });
    }

    [Fact]
    public void DeleteWinlogonValue_ShouldThrowInvalidOperationException_WhenTheKeyIsMissing()
    {
        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => CreateSut().DeleteWinlogonValue("DefaultPassword"));

        exception.Message.ShouldBe("Winlogon Registry Key not found.");
        _sandbox.GetSubKeyNames().ShouldBeEmpty();
    }

    [Fact]
    public void GetPasswordLessValue_ShouldReadTheValue_WithoutWriteAccess()
    {
        CreateReadOnlyKey(PasswordLessPath, PasswordLessValueName, 2);

        CreateSut().GetPasswordLessValue(PasswordLessValueName).ShouldBe(2);
    }

    [Fact]
    public void GetPasswordLessValue_ShouldBeNull_WhenTheKeyOrTheValueIsMissing()
    {
        WindowsLogonSettingsWrapper sut = CreateSut();

        sut.GetPasswordLessValue(PasswordLessValueName).ShouldBeNull();

        _sandbox.CreateSubKey(PasswordLessPath).Dispose();
        sut.GetPasswordLessValue(PasswordLessValueName).ShouldBeNull();
    }

    [Fact]
    public void TrySetPasswordLessValue_ShouldWriteADword_WhenTheKeyExists()
    {
        _sandbox.CreateSubKey(PasswordLessPath).Dispose();

        CreateSut().TrySetPasswordLessValue(PasswordLessValueName, 2).ShouldBeTrue();

        using RegistryKey key = _sandbox.OpenSubKey(PasswordLessPath)!;
        key.GetValue(PasswordLessValueName).ShouldBe(2);
        key.GetValueKind(PasswordLessValueName).ShouldBe(RegistryValueKind.DWord);
    }

    [Fact]
    public void TrySetPasswordLessValue_ShouldReturnFalse_WithoutCreatingTheKey_WhenTheKeyIsMissing()
    {
        CreateSut().TrySetPasswordLessValue(PasswordLessValueName, 2).ShouldBeFalse();

        _sandbox.GetSubKeyNames().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("secret-password")]
    [InlineData(null)]
    public void StoreLsaSecret_ShouldHandTheSecretToTheLsa(string? value)
    {
        CreateSut().StoreLsaSecret("DefaultPassword", value);

        _lsaSecrets.Received(1).StoreSecret("DefaultPassword", value);
    }

    private WindowsLogonSettingsWrapper CreateSut() => new(_lsaSecrets, _sandbox, WinlogonPath, PasswordLessPath);

    /// <summary>
    /// Creates a key that the current user may read and delete, but not change, like HKLM for a user without administrator rights.
    /// </summary>
    private void CreateReadOnlyKey(string path, string valueName, object value)
    {
        using (RegistryKey key = _sandbox.CreateSubKey(path, writable: true))
        {
            key.SetValue(valueName, value);
        }

        _readOnlyKeys.Add(path);

        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        RegistrySecurity readOnly = new();
        readOnly.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        readOnly.AddAccessRule(new RegistryAccessRule(identity.User!, RegistryRights.ReadKey | RegistryRights.Delete, AccessControlType.Allow));

        using RegistryKey permissions = _sandbox.OpenSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ChangePermissions | RegistryRights.ReadPermissions)!;
        permissions.SetAccessControl(readOnly);

        Should.Throw<System.Security.SecurityException>(() => _sandbox.OpenSubKey(path, writable: true)?.Dispose());
    }
}
