using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers;

[SupportedOSPlatform("windows")]
public sealed partial class WindowsLogonSettingsWrapper : IWindowsLogonSettingsWrapper
{
    private const uint LsaPolicyAccessRights = 0x00000020 | 0x00000800;
    private const string PasswordLessDevicePath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\PasswordLess\Device";
    private const string WinLogonKeyNotFoundExceptionMessage = "Winlogon Registry Key not found.";
    private const string WinLogonPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon";

    public object? GetWinlogonValue(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(WinLogonPath, false);

        return key?.GetValue(name);
    }

    public void SetWinlogonValue(string name, string value)
    {
        using var key = OpenWinlogonKeyForWriting();

        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void DeleteWinlogonValue(string name)
    {
        using var key = OpenWinlogonKeyForWriting();

        key.DeleteValue(name, false);
    }

    public object? GetPasswordLessValue(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(PasswordLessDevicePath, false);

        return key?.GetValue(name);
    }

    public bool TrySetPasswordLessValue(string name, int value)
    {
        using var key = Registry.LocalMachine.OpenSubKey(PasswordLessDevicePath, true);

        if (key is null)
        {
            return false;
        }

        key.SetValue(name, value, RegistryValueKind.DWord);

        return true;
    }

    public void StoreLsaSecret(string keyName, string? value)
    {
        LsaUnicodeString secretKey = default;
        LsaUnicodeString secretValue = default;
        IntPtr lsaPolicyHandle = IntPtr.Zero;

        try
        {
            secretKey = InitLsaString(keyName);
            if (value is not null)
            {
                secretValue = InitLsaString(value);
            }

            var objectAttributes = new LsaObjectAttributes();
            var localsystem = IntPtr.Zero;

            var result = LsaOpenPolicy(ref localsystem, ref objectAttributes, LsaPolicyAccessRights, out lsaPolicyHandle);
            if (result != 0)
            {
                uint winError = LsaNtStatusToWinError(result);
                throw new Win32Exception((int)winError, $"LsaOpenPolicy failed with NTSTATUS 0x{result:X8}.");
            }

            if (value is null)
            {
                result = LsaStorePrivateData(lsaPolicyHandle, ref secretKey, IntPtr.Zero);
            }
            else
            {
                result = LsaStorePrivateData(lsaPolicyHandle, ref secretKey, ref secretValue);
            }

            if (result != 0)
            {
                uint winError = LsaNtStatusToWinError(result);
                throw new Win32Exception((int)winError, $"LsaStorePrivateData failed with NTSTATUS 0x{result:X8}.");
            }
        }
        finally
        {
            if (lsaPolicyHandle != IntPtr.Zero)
            {
                _ = LsaClose(lsaPolicyHandle);
            }

            FreeLsaString(secretKey);
            FreeLsaString(secretValue);
        }
    }

    private static RegistryKey OpenWinlogonKeyForWriting() =>
        Registry.LocalMachine.OpenSubKey(WinLogonPath, true)
        ?? throw new InvalidOperationException(WinLogonKeyNotFoundExceptionMessage);

    private static void FreeLsaString(LsaUnicodeString lus)
    {
        if (lus.Buffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(lus.Buffer);
        }
    }

    private static LsaUnicodeString InitLsaString(string s)
    {
        return new LsaUnicodeString
        {
            Length = (ushort)(s.Length * 2),
            MaximumLength = (ushort)((s.Length + 1) * 2),
            Buffer = Marshal.StringToHGlobalUni(s)
        };
    }

    [LibraryImport("advapi32.dll")]
    private static partial uint LsaClose(IntPtr ObjectHandle);

    [LibraryImport("advapi32.dll")]
    private static partial uint LsaNtStatusToWinError(uint status);

    [LibraryImport("advapi32.dll")]
    private static partial uint LsaOpenPolicy(ref IntPtr SystemName, ref LsaObjectAttributes ObjectAttributes, uint DesiredAccess, out IntPtr PolicyHandle);

    [LibraryImport("advapi32.dll", EntryPoint = "LsaStorePrivateData")]
    private static partial uint LsaStorePrivateData(IntPtr PolicyHandle, ref LsaUnicodeString KeyName, ref LsaUnicodeString PrivateData);

    [LibraryImport("advapi32.dll", EntryPoint = "LsaStorePrivateData")]
    private static partial uint LsaStorePrivateData(IntPtr PolicyHandle, ref LsaUnicodeString KeyName, IntPtr PrivateData);


    [StructLayout(LayoutKind.Sequential)]
    private struct LsaUnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LsaObjectAttributes
    {
        public int Length;
        public IntPtr RootDirectory;
        public IntPtr ObjectName;
        public uint Attributes;
        public IntPtr SecurityDescriptor;
        public IntPtr SecurityQualityOfService;
    }
}
