using System;
using System.Globalization;
using System.IO;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Display;

using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;

public static class LoggingServiceExtensions
{
    private const int DefaultRetainedFileCount = 7;
    private const long DefaultFileSizeLimitBytes = 10L * 1024 * 1024;
    private const string LogFileNameTemplate = "ebrestarter-.log";

    private const string MinimumLevelConfigurationKey = "Logging:MinimumLevel";

    private const string OutputTemplate =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] ({SourceContext}) {Message:lj}{NewLine}{Properties:j}{NewLine}{Exception}";

    public static IServiceCollection AddApplicationLogging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // Logging starts before the service provider exists, so the path adapters are created here directly.
        string logDirectory = new AdapterWindowsOsAppPathProvider(new AdapterWindowsAppPathProvider()).RetrieveLogDirectoryPath();
        LogLevel minimumLevel = LogLevelHelper.ParseMinimumLevel(configuration[MinimumLevelConfigurationKey]);

        LoggerConfiguration loggerConfiguration = new LoggerConfiguration()
            .MinimumLevel.Is(ToSerilogLevel(minimumLevel))
            .Enrich.FromLogContext();

        // Without a log folder the app still has to start: it must keep surfing and restarting, only without a log file.
        if (TryCreateDirectory(logDirectory))
        {
            UserProfileMaskingFormatter formatter = new(
                new MessageTemplateTextFormatter(OutputTemplate, CultureInfo.InvariantCulture),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

            loggerConfiguration.WriteTo.File(
                formatter,
                path: Path.Combine(logDirectory, LogFileNameTemplate),
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: DefaultFileSizeLimitBytes,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: DefaultRetainedFileCount,
                shared: true);
        }

        Logger serilogLogger = loggerConfiguration.CreateLogger();

        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddDebug();

            builder.AddSerilog(serilogLogger, dispose: true);
            builder.SetMinimumLevel(minimumLevel);
        });

        return services;
    }

    private static bool TryCreateDirectory(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static LogEventLevel ToSerilogLevel(LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => LogEventLevel.Verbose,
            LogLevel.Debug => LogEventLevel.Debug,
            LogLevel.Warning => LogEventLevel.Warning,
            LogLevel.Error => LogEventLevel.Error,
            LogLevel.Critical => LogEventLevel.Fatal,
            _ => LogEventLevel.Information
        };
    }
}
