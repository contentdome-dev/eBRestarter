namespace eBRestarter.Core.Domain.ValueObjects;

/// <summary>
/// Immutable snapshot of all persisted application settings.
/// </summary>
/// <remarks>
/// Changes create a new snapshot (<c>with</c> expressions or the <c>With…</c> methods of the parts).
/// The property names are the JSON names of the configuration file and must not be renamed.
/// </remarks>
public sealed record AppConfig
{
    public string Username { get; init; } = string.Empty;

    public BrowserSettings Browser { get; init; } = new();

    public GeneralSettings Settings { get; init; } = new();

    public ComputerRestartSettings Computer { get; init; } = new();
}
