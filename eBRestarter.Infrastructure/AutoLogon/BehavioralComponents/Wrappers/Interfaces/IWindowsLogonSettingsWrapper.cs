namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;

/// <summary>
/// The Windows settings for the logon: values of the Winlogon key, the passwordless setting of Windows Hello
/// (both in HKLM) and the LSA secrets. Only this wrapper calls Windows; the decisions stay in the adapter.
/// </summary>
public interface IWindowsLogonSettingsWrapper
{
    /// <summary>Reads a value of the Winlogon key; <see langword="null"/> if the key or the value does not exist.</summary>
    object? GetWinlogonValue(string name);

    /// <summary>Writes a string value to the Winlogon key; throws <see cref="InvalidOperationException"/> if the key does not exist.</summary>
    void SetWinlogonValue(string name, string value);

    /// <summary>Deletes a value of the Winlogon key if it exists; throws <see cref="InvalidOperationException"/> if the key does not exist.</summary>
    void DeleteWinlogonValue(string name);

    /// <summary>Reads a value of the passwordless key of Windows Hello; <see langword="null"/> if the key or the value does not exist.</summary>
    object? GetPasswordLessValue(string name);

    /// <summary>
    /// Writes a DWORD value to the passwordless key of Windows Hello. Returns <see langword="false"/> without creating
    /// the key if it does not exist, because the key is specific to the system.
    /// </summary>
    bool TrySetPasswordLessValue(string name, int value);

    /// <summary>Stores <paramref name="value"/> as the LSA secret <paramref name="keyName"/>; <see langword="null"/> deletes the secret.</summary>
    void StoreLsaSecret(string keyName, string? value);
}
