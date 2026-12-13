using eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers;

[SupportedOSPlatform("windows")]
public sealed partial class LsaSecretWrapper : ILsaSecretWrapper
{
    private const uint LsaPolicyAccessRights = 0x00000020 | 0x00000800;
    private const uint StatusObjectNameNotFound = 0xC0000034;

    public void StoreSecret(string keyName, string? value)
    {
        LsaUnicodeString secretKey = default;
        LsaUnicodeString secretValue = default;

        try
        {
            secretKey = InitLsaString(keyName);

            if (value is not null)
            {
                secretValue = InitLsaString(value);
            }

            using SafeLsaPolicyHandle lsaPolicyHandle = OpenPolicyHandle();

            uint result;

            if (value is null)
            {
                result = LsaStorePrivateData(lsaPolicyHandle, ref secretKey, IntPtr.Zero);
            }
            else
            {
                result = LsaStorePrivateData(lsaPolicyHandle, ref secretKey, ref secretValue);
            }

            // Deleting a secret that does not exist (auto-logon was never set up or is already off) is no failure.
            bool isMissingSecretDeleted = value is null && result == StatusObjectNameNotFound;

            if (result != 0 && isMissingSecretDeleted is false)
            {
                uint winError = LsaNtStatusToWinError(result);

                throw new Win32Exception((int)winError, $"LsaStorePrivateData failed with NTSTATUS 0x{result:X8}.");
            }
        }
        finally
        {
            FreeLsaString(secretKey);

            // The copy of the password is overwritten before the memory is released.
            if (secretValue.Buffer != IntPtr.Zero)
            {
                Marshal.ZeroFreeGlobalAllocUnicode(secretValue.Buffer);
            }
        }
    }

    private static SafeLsaPolicyHandle OpenPolicyHandle()
    {
        LsaObjectAttributes objectAttributes = new();

        // No system name: the policy of this computer.
        uint result = LsaOpenPolicy(IntPtr.Zero, ref objectAttributes, LsaPolicyAccessRights, out SafeLsaPolicyHandle lsaPolicyHandle);

        if (result != 0)
        {
            lsaPolicyHandle.Dispose();

            uint winError = LsaNtStatusToWinError(result);

            throw new Win32Exception((int)winError, $"LsaOpenPolicy failed with NTSTATUS 0x{result:X8}.");
        }

        return lsaPolicyHandle;
    }

    private static void FreeLsaString(LsaUnicodeString lsaString)
    {
        if (lsaString.Buffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(lsaString.Buffer);
        }
    }

    private static LsaUnicodeString InitLsaString(string value)
    {
        return new LsaUnicodeString
        {
            Length = (ushort)(value.Length * 2),
            MaximumLength = (ushort)((value.Length + 1) * 2),
            Buffer = Marshal.StringToHGlobalUni(value)
        };
    }

    [LibraryImport("advapi32.dll")]
    private static partial uint LsaClose(IntPtr ObjectHandle);

    [LibraryImport("advapi32.dll")]
    private static partial uint LsaNtStatusToWinError(uint status);

    [LibraryImport("advapi32.dll")]
    private static partial uint LsaOpenPolicy(IntPtr SystemName, ref LsaObjectAttributes ObjectAttributes, uint DesiredAccess, out SafeLsaPolicyHandle PolicyHandle);

    [LibraryImport("advapi32.dll", EntryPoint = "LsaStorePrivateData")]
    private static partial uint LsaStorePrivateData(SafeLsaPolicyHandle PolicyHandle, ref LsaUnicodeString KeyName, ref LsaUnicodeString PrivateData);

    [LibraryImport("advapi32.dll", EntryPoint = "LsaStorePrivateData")]
    private static partial uint LsaStorePrivateData(SafeLsaPolicyHandle PolicyHandle, ref LsaUnicodeString KeyName, IntPtr PrivateData);


    private sealed partial class SafeLsaPolicyHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public SafeLsaPolicyHandle() : base(ownsHandle: true)
        {
        }

        protected override bool ReleaseHandle()
        {
            return LsaClose(handle) == 0;
        }
    }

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
