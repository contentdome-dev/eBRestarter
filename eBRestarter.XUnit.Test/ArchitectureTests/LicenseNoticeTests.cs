using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Providers;

namespace eBRestarter.XUnit.Test.ArchitectureTests;

/// <summary>
/// Packages and images that ship with the app need their license notices.
/// </summary>
[Trait("Category", "Architecture")]
public sealed partial class LicenseNoticeTests
{
    private const string UpdateHint = "run scripts/Update-ThirdPartyNotices.ps1 and review the changes";

    /// <summary>
    /// Packages that are only needed to build the app. The script uses the same list.
    /// </summary>
    private static readonly string[] BuildOnlyPackages =
    [
        "Microsoft.NET.ILLink.Tasks",
        "Microsoft.Windows.SDK.BuildTools",
        "Microsoft.Windows.SDK.BuildTools.MSIX"
    ];

    private static readonly string Notices = ReadRepositoryFile("THIRD-PARTY-NOTICES.txt");

    [Fact]
    public void EveryShippedPackage_ShouldBeListedWithItsVersion()
    {
        var noticeLines = Notices.Split('\n').Select(line => line.TrimEnd()).ToList();
        using var lockFile = JsonDocument.Parse(DesktopSources.Read("packages.lock.json"));

        var missing = lockFile.RootElement.GetProperty("dependencies").EnumerateObject()
            .SelectMany(target => target.Value.EnumerateObject())
            .Where(package => package.Value.GetProperty("type").GetString() != "Project" && !BuildOnlyPackages.Contains(package.Name))
            .Select(package => $" {package.Name} {package.Value.GetProperty("resolved").GetString()}")
            .Distinct()
            .Where(package => !noticeLines.Any(line => line.EndsWith(package, StringComparison.Ordinal)))
            .ToList();

        missing.ShouldBeEmpty(UpdateHint);
    }

    [Fact]
    public void EveryListedLicenseText_ShouldExist()
    {
        var listed = LicenseTextPath().Matches(Notices).Select(match => match.Value).ToList();

        listed.ShouldNotBeEmpty();
        listed.Where(path => !File.Exists(Path.Combine(DesktopSources.RepositoryRoot, path))).ShouldBeEmpty(UpdateHint);
    }

    [Fact]
    public void EveryIcon_ShouldBeCreditedInTheAboutDialogAndInTheNotices()
    {
        var icons = Directory
            .EnumerateFiles(Path.Combine(DesktopSources.ProjectDirectory, "Resources", "Visuals", "Icons"), "*", SearchOption.AllDirectories)
            .Select(path => "/" + Path.GetRelativePath(DesktopSources.ProjectDirectory, path).Replace('\\', '/'))
            .ToList();

        new IconCreditProvider().GetIconCredits().Select(credit => credit.IconImageSource).ShouldBe(icons, ignoreOrder: true);
        icons.Where(icon => !Notices.Contains(Path.GetFileName(icon), StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Fact]
    public void CopyrightOfTheApp_ShouldMatchTheNoticeFile()
    {
        string? copyright = typeof(IconCreditProvider).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright;

        copyright.ShouldNotBeNullOrEmpty();
        ReadRepositoryFile("NOTICE").ShouldContain(copyright);
    }

    private static string ReadRepositoryFile(string name) => File.ReadAllText(Path.Combine(DesktopSources.RepositoryRoot, name));

    [GeneratedRegex(@"(?<=\s)licenses/\S+")]
    private static partial Regex LicenseTextPath();
}
