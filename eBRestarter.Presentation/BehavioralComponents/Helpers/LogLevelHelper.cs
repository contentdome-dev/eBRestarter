using Microsoft.Extensions.Logging;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Reads the minimum log level of the setting "Logging:MinimumLevel".
/// </summary>
public static class LogLevelHelper
{
    /// <summary>
    /// Accepts the Serilog names (Verbose … Fatal) and the Microsoft names (Trace … Critical) without regard to case.
    /// Numbers, unknown names and a missing value give <see cref="LogLevel.Information"/>.
    /// </summary>
    public static LogLevel ParseMinimumLevel(string? configuredValue)
    {
        return configuredValue?.Trim().ToUpperInvariant() switch
        {
            "VERBOSE" or "TRACE" => LogLevel.Trace,
            "DEBUG" => LogLevel.Debug,
            "WARNING" => LogLevel.Warning,
            "ERROR" => LogLevel.Error,
            "FATAL" or "CRITICAL" => LogLevel.Critical,
            _ => LogLevel.Information
        };
    }
}
