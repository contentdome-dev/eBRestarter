using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed class AdapterWindowsRegistryRepository : IOutboundPortSystemConfigurationRepository
{
    private const string FailedToCreateOrOpenSubKeyExceptionMessage = "Failed to create or open registry subkey '{0}'.";
    private const string FailedToCreateOrOpenSystemSubKeyExceptionMessage = "Failed to create or open system registry subkey '{0}'.";
    private const string InsufficientPermissionsSystemSubKeyExceptionMessage = "Insufficient permissions to write to system registry subkey '{0}'. The application must be run as Administrator.";


    private static readonly CompositeFormat FailedToCreateOrOpenSubKeyCompositeFormat = CompositeFormat.Parse(FailedToCreateOrOpenSubKeyExceptionMessage);
    private static readonly CompositeFormat FailedToCreateOrOpenSystemSubKeyCompositeFormat = CompositeFormat.Parse(FailedToCreateOrOpenSystemSubKeyExceptionMessage);
    private static readonly CompositeFormat InsufficientPermissionsSystemSubKeyCompositeFormat = CompositeFormat.Parse(InsufficientPermissionsSystemSubKeyExceptionMessage);


    public void DeleteUserValue(string subKey, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subKey);
        ArgumentNullException.ThrowIfNull(name);

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(subKey, true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    public object? GetSystemValue(string subKey, string valueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subKey);
        ArgumentNullException.ThrowIfNull(valueName);

        using RegistryKey machine = OpenLocalMachine();
        using RegistryKey? key = machine.OpenSubKey(subKey, false);
        return key?.GetValue(valueName);
    }

    // The 64-bit view also from a 32-bit build: otherwise Windows would redirect the system settings to WOW6432Node,
    // where it does not read them.
    private static RegistryKey OpenLocalMachine() => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

    public object? GetUserValue(string subKey, string valueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subKey);
        ArgumentNullException.ThrowIfNull(valueName);

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(subKey, false);
        return key?.GetValue(valueName);
    }

    public Dictionary<string, object> GetUserValues(string subKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subKey);

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(subKey);
        if (key is null)
        {
            return [];
        }

        Dictionary<string, object> result = new(key.ValueCount, StringComparer.OrdinalIgnoreCase);
        foreach (string name in key.GetValueNames())
        {
            if (key.GetValue(name) is { } val)
            {
                result[name] = val;
            }
        }

        return result;
    }

    public void SetSystemValue(string subKey, string name, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subKey);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        try
        {
            using RegistryKey machine = OpenLocalMachine();
            using RegistryKey? key = machine.CreateSubKey(subKey);
            
            if (key is null)
            {
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, FailedToCreateOrOpenSystemSubKeyCompositeFormat, subKey));
            }

            key.SetValue(name, value);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnauthorizedAccessException(string.Format(CultureInfo.InvariantCulture, InsufficientPermissionsSystemSubKeyCompositeFormat, subKey), ex);
        }
    }

    public void SetUserValue(string subKey, string name, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subKey);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        using RegistryKey? key = Registry.CurrentUser.CreateSubKey(subKey);
        if (key is null)
        {
            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, FailedToCreateOrOpenSubKeyCompositeFormat, subKey));
        }

        key.SetValue(name, value);
    }
}