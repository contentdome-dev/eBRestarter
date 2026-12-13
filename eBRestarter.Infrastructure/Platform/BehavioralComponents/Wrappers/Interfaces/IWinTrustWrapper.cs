namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

/// <summary>
/// Checks the Authenticode signature of a file with WinVerifyTrust. Only this wrapper calls Windows; which result
/// counts as trusted stays in the adapter.
/// </summary>
public interface IWinTrustWrapper
{
    /// <summary>
    /// Verifies the embedded signature of <paramref name="filePath"/> and its certificate chain, including the
    /// revocation of the whole chain, without any user interface. Returns the status of WinVerifyTrust:
    /// 0 if the signature is valid and trusted, otherwise an error code such as <c>TRUST_E_NOSIGNATURE</c>.
    /// </summary>
    int VerifyFileSignature(string filePath);
}
