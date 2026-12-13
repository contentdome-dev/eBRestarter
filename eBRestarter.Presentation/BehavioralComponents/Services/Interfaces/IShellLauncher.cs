namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

/// <summary>
/// Opens a target with the program Windows associates with it (shell execute). It does not check the target;
/// <see cref="IUrlLauncher"/> only passes web URLs.
/// </summary>
public interface IShellLauncher
{
    /// <summary>
    /// Opens <paramref name="target"/> using the default Windows shell association.
    /// </summary>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows could not open the target.</exception>
    /// <exception cref="InvalidOperationException">No process could be started for the target.</exception>
    void Open(string target);
}
