using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers;

[SupportedOSPlatform("windows")]
public sealed class WindowsLogonSettingsWrapper : IWindowsLogonSettingsWrapper
{
    private const string PasswordLessDevicePath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\PasswordLess\Device";
    private const string WinLogonKeyNotFoundExceptionMessage = "Winlogon Registry Key not found.";
    private const string WinLogonPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon";

    private readonly ILsaSecretWrapper _lsaSecrets;
    private readonly string _passwordLessDevicePath;
    private readonly RegistryKey _root;
    private readonly string _winlogonPath;


    [ActivatorUtilitiesConstructor]
    public WindowsLogonSettingsWrapper(ILsaSecretWrapper lsaSecrets) : this(lsaSecrets, RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64), WinLogonPath, PasswordLessDevicePath)
    {
    }

    /// <summary>
    /// Initializes the wrapper with explicit registry root and subkey paths.
    /// </summary>
    /// <param name="lsaSecrets">Stores the LSA secrets.</param>
    /// <param name="root">
    /// The key both paths are relative to: the 64-bit view of HKEY_LOCAL_MACHINE for the real settings, so that a 32-bit
    /// build does not write to WOW6432Node.
    /// </param>
    /// <param name="winlogonPath">Path of the Winlogon key below <paramref name="root"/>.</param>
    /// <param name="passwordLessDevicePath">Path of the passwordless key of Windows Hello below <paramref name="root"/>.</param>
    public WindowsLogonSettingsWrapper(ILsaSecretWrapper lsaSecrets, RegistryKey root, string winlogonPath, string passwordLessDevicePath)
    {
        _lsaSecrets = lsaSecrets;
        _root = root;
        _winlogonPath = winlogonPath;
        _passwordLessDevicePath = passwordLessDevicePath;
    }


    public object? GetWinlogonValue(string name)
    {
        using RegistryKey? key = _root.OpenSubKey(_winlogonPath, false);

        return key?.GetValue(name);
    }

    public void SetWinlogonValue(string name, string value)
    {
        using RegistryKey key = OpenWinlogonKeyForWriting();

        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void DeleteWinlogonValue(string name)
    {
        using RegistryKey key = OpenWinlogonKeyForWriting();

        key.DeleteValue(name, false);
    }

    public object? GetPasswordLessValue(string name)
    {
        using RegistryKey? key = _root.OpenSubKey(_passwordLessDevicePath, false);

        return key?.GetValue(name);
    }

    public bool TrySetPasswordLessValue(string name, int value)
    {
        using RegistryKey? key = _root.OpenSubKey(_passwordLessDevicePath, true);

        if (key is null)
        {
            return false;
        }

        key.SetValue(name, value, RegistryValueKind.DWord);

        return true;
    }

    public void StoreLsaSecret(string keyName, string? value)
    {
        _lsaSecrets.StoreSecret(keyName, value);
    }

    private RegistryKey OpenWinlogonKeyForWriting()
    {
        RegistryKey? key = _root.OpenSubKey(_winlogonPath, true);

        if (key is null)
        {
            throw new InvalidOperationException(WinLogonKeyNotFoundExceptionMessage);
        }

        return key;
    }
}
