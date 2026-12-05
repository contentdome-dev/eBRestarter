namespace eBRestarter.Core.Application.Settings.ObjectArchetypes.Exceptions;

/// <summary>
/// A settings change applies to the running application, but the configuration file could not be written.
/// </summary>
/// <remarks>
/// The next successful save writes the change as well. Until then it is lost when the application ends.
/// </remarks>
public sealed class SettingsNotSavedException : Exception
{
    public SettingsNotSavedException()
        : base("The settings change applies, but the configuration file could not be written.")
    {
    }

    public SettingsNotSavedException(string message)
        : base(message)
    {
    }

    public SettingsNotSavedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
