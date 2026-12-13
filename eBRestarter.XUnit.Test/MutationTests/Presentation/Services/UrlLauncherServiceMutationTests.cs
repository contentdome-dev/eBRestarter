using System.ComponentModel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Services;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Services;

/// <summary>
/// The shell is a substitute, so no test opens a URL or starts a process.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class UrlLauncherServiceMutationTests
{
    private readonly FakeLogger<UrlLauncherService> _logger = new();
    private readonly IShellLauncher _shell = Substitute.For<IShellLauncher>();

    private UrlLauncherService Create() => new(_shell, _logger);

    [Theory]
    [InlineData("https://www.ebesucher.de/", "https://www.ebesucher.de/")]
    [InlineData("http://example.com/page?q=1", "http://example.com/page?q=1")]
    [InlineData("HTTPS://Example.COM", "https://example.com/")]
    public void OpenUrl_ShouldOpenAWebUrlInTheDefaultBrowser(string url, string expectedTarget)
    {
        bool opened = Create().OpenUrl(url);

        opened.ShouldBeTrue();
        _shell.Received(1).Open(expectedTarget);
        _logger.Collector.GetSnapshot().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("file:///C:/Windows/System32/cmd.exe")]
    [InlineData(@"C:\Windows\System32\cmd.exe")]
    [InlineData("ms-settings:privacy")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/file")]
    [InlineData("www.ebesucher.de")]
    [InlineData("")]
    public void OpenUrl_ShouldBlockAndLog_WhenTheTargetIsNoWebUrl(string url)
    {
        bool opened = Create().OpenUrl(url);

        opened.ShouldBeFalse();
        _shell.DidNotReceiveWithAnyArgs().Open(default!);
        FakeLogRecord record = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        record.Level.ShouldBe(LogLevel.Warning);
        record.Id.Id.ShouldBe(LogEventIds.Security.UnsafeUrlLaunchBlocked);
    }

    public static TheoryData<Exception> ExpectedShellFailures => new()
    {
        new Win32Exception(2),
        new InvalidOperationException("No process"),
    };

    [Theory]
    [MemberData(nameof(ExpectedShellFailures))]
    public void OpenUrl_ShouldReportFailureAndLogIt_WhenTheShellCannotOpenTheUrl(Exception failure)
    {
        _shell.When(shell => shell.Open(Arg.Any<string>())).Throw(failure);

        bool opened = Create().OpenUrl("https://www.ebesucher.de/");

        opened.ShouldBeFalse();
        FakeLogRecord record = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        record.Level.ShouldBe(LogLevel.Error);
        record.Id.Id.ShouldBe(LogEventIds.OperatingSystem.ProcessStartFailed);
        record.Exception.ShouldBeSameAs(failure);
    }

    [Fact]
    public void OpenUrl_ShouldPassOnUnexpectedFailures()
    {
        _shell.When(shell => shell.Open(Arg.Any<string>())).Throw(new UnauthorizedAccessException("Denied"));

        Should.Throw<UnauthorizedAccessException>(() => Create().OpenUrl("https://www.ebesucher.de/"));
    }
}
