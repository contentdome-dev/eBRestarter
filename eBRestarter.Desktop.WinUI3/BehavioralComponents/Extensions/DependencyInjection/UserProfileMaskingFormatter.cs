using System.Globalization;
using System.IO;
using Serilog.Events;
using Serilog.Formatting;
using eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions.DependencyInjection;

/// <summary>
/// Writes log lines with the user profile folder replaced by %USERPROFILE%, in messages, properties and exceptions
/// alike. The folder name usually is the Windows user name, which a shared log file would otherwise give away.
/// </summary>
internal sealed class UserProfileMaskingFormatter(ITextFormatter inner, string? userProfilePath) : ITextFormatter
{
    private readonly ITextFormatter _inner = inner;
    private readonly string? _userProfilePath = userProfilePath;

    public void Format(LogEvent logEvent, TextWriter output)
    {
        using var line = new StringWriter(CultureInfo.InvariantCulture);
        _inner.Format(logEvent, line);

        output.Write(LogRedaction.MaskUserProfilePath(line.ToString(), _userProfilePath));
    }
}
