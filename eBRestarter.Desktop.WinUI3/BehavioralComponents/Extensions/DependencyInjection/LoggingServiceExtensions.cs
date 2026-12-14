using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Display;
using System;
using System.Globalization;
using System.IO;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;

public static class LoggingServiceExtensions
{
    private const long BytesPerMegabyte = 1024L * 1024;
    private const long DefaultFileSizeLimitBytes = 10L * BytesPerMegabyte;
    private const int DefaultRetainedFileCount = 7;
    private const string LogFileNameTemplate = "ebrestarter-.log";
    private const string MinimumLevelConfigurationKey = "Logging:MinimumLevel";

    private const string OutputTemplate =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] ({SourceContext}) " +
        "{Message:lj}{NewLine}" +
        "{Properties:j}{NewLine}" +
        "{Exception}";

    public static IServiceCollection AddApplicationLogging(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        string logDirectory = ResolveLogDirectory();
        LogLevel minimumLevel = LogLevelHelper.ParseMinimumLevel(configuration[MinimumLevelConfigurationKey]);
        Logger serilogLogger = CreateSerilogLogger(minimumLevel, logDirectory);

        services.AddLogging(loggingBuilder =>
        {
            loggingBuilder.ClearProviders();
            loggingBuilder.AddDebug();
            loggingBuilder.AddSerilog(serilogLogger, dispose: true);
            loggingBuilder.SetMinimumLevel(minimumLevel);
        });

        return services;
    }

    private static void ConfigureFileSink(LoggerConfiguration loggerConfiguration, string logDirectory)
    {
        MessageTemplateTextFormatter textFormatter = new(OutputTemplate, CultureInfo.InvariantCulture);

        string userProfilePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        UserProfileMaskingFormatter formatter = new(textFormatter, userProfilePath);

        string logFilePath = Path.Combine(logDirectory, LogFileNameTemplate);

        loggerConfiguration.WriteTo.File(
            formatter,
            path: logFilePath,
            rollingInterval: RollingInterval.Day,
            fileSizeLimitBytes: DefaultFileSizeLimitBytes,
            rollOnFileSizeLimit: true,
            retainedFileCountLimit: DefaultRetainedFileCount,
            shared: true);
    }

    private static Logger CreateSerilogLogger(LogLevel minimumLevel, string logDirectory)
    {
        LoggerConfiguration loggerConfiguration = new();

        loggerConfiguration.MinimumLevel.Is(ToSerilogLevel(minimumLevel));
        loggerConfiguration.Enrich.FromLogContext();

        // Without a log folder the app still has to start: it must keep surfing and restarting, only without a log file.
        if (TryCreateDirectory(logDirectory))
        {
            ConfigureFileSink(loggerConfiguration, logDirectory);
        }

        return loggerConfiguration.CreateLogger();
    }

    private static string ResolveLogDirectory()
    {
        // Logging starts before the service provider exists, so the path adapters are created here directly.
        AdapterWindowsAppPathProvider appPathProvider = new();
        AdapterWindowsOsAppPathProvider osAppPathProvider = new(appPathProvider);

        return osAppPathProvider.RetrieveLogDirectoryPath();
    }

    private static LogEventLevel ToSerilogLevel(LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => LogEventLevel.Verbose,

            LogLevel.Debug => LogEventLevel.Debug,

            LogLevel.Information => LogEventLevel.Information,

            LogLevel.Warning => LogEventLevel.Warning,

            LogLevel.Error => LogEventLevel.Error,

            LogLevel.Critical => LogEventLevel.Fatal,

            _ => LogEventLevel.Information,
        };
    }

    private static bool TryCreateDirectory(string directoryPath)
    {
        try
        {
            Directory.CreateDirectory(directoryPath);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
