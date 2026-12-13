using System.Globalization;
using System.Management;
using Shouldly;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Only reads from WMI, and only the test process itself or processes that cannot exist.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class WmiQueryWrapperMutationTests
{
    private readonly WmiQueryWrapper _sut = new();

    [Fact]
    public void Query_ShouldReturnTheRequestedPropertiesOfEveryResult()
    {
        string query = string.Format(CultureInfo.InvariantCulture, "SELECT ProcessId, Name FROM Win32_Process WHERE ProcessId = {0}", Environment.ProcessId);

        IReadOnlyDictionary<string, object?> row = _sut.Query(query, new[] { "ProcessId", "Name" }).ShouldHaveSingleItem();

        row.Keys.ShouldBe(new[] { "ProcessId", "Name" }, ignoreOrder: true);
        Convert.ToInt32(row["ProcessId"], CultureInfo.InvariantCulture).ShouldBe(Environment.ProcessId);
        row["Name"].ShouldBeOfType<string>().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Query_ShouldReturnNothing_WhenNoObjectMatches()
    {
        string query = $"SELECT ProcessId FROM Win32_Process WHERE Name = 'eB_NoSuchProcess_{Guid.NewGuid():N}.exe'";

        _sut.Query(query, new[] { "ProcessId" }).ShouldBeEmpty();
    }

    [Fact]
    public void CreateQueryOptions_ShouldLimitEveryQueryToThirtySeconds_AndReadItOnlyOnce()
    {
        System.Management.EnumerationOptions options = WmiQueryWrapper.CreateQueryOptions();

        options.Timeout.ShouldBe(TimeSpan.FromSeconds(30));
        options.ReturnImmediately.ShouldBeTrue();
        options.Rewindable.ShouldBeFalse();
    }

    [Fact]
    public void Query_ShouldThrowManagementException_WhenTheClassDoesNotExist()
    {
        Should.Throw<ManagementException>(() => _sut.Query("SELECT Name FROM Win32_eBRestarterNoSuchClass", new[] { "Name" }));
    }
}
