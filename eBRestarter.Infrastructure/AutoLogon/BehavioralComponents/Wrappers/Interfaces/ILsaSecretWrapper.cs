namespace eBRestarter.Infrastructure.AutoLogon.BehavioralComponents.Wrappers.Interfaces;

/// <summary>
/// Stores the private data (secrets) of the local security authority (LSA). Only this wrapper calls Windows.
/// </summary>
public interface ILsaSecretWrapper
{
    /// <summary>
    /// Stores <paramref name="value"/> as the LSA secret <paramref name="keyName"/>; <see langword="null"/> deletes the secret.
    /// Throws <see cref="System.ComponentModel.Win32Exception"/> if Windows rejects the change.
    /// </summary>
    void StoreSecret(string keyName, string? value);
}
