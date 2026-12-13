using LiveChartsCore.SkiaSharpView;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelGeneralOverviewTests
{
    private const int DayView = 1;
    private const int HourView = 0;
    private const int MonthView = 2;
    private const double RegularTextSize = 12;

    private static ViewModelGeneralOverview Create()
    {
        (Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository _) = InMemoryAppConfigRepository.CreateStore();

        return new ViewModelGeneralOverview(
            Substitute.For<IInboundPortEVisitorAccountService>(),
            Substitute.For<ILocalizationProvider>(),
            NullLogger<ViewModelGeneralOverview>.Instance,
            Substitute.For<INavigationService>(),
            store,
            new FakeTimeProvider(),
            new ImmediateUiDispatcher());
    }

    private static Axis XAxis(ViewModelGeneralOverview sut, int view)
    {
        sut.SelectedPivotIndex = view;
        return sut.XAxes.OfType<Axis>().Single();
    }

    [Theory]
    [InlineData(HourView)]
    [InlineData(DayView)]
    [InlineData(MonthView)]
    public void WideChart_ShouldLabelEveryColumnInTheRegularSize(int view)
    {
        using ViewModelGeneralOverview sut = Create();

        sut.FitXAxisLabels(chartWidth: 900);

        Axis axis = XAxis(sut, view);
        axis.ForceStepToMin.ShouldBeTrue();
        axis.MinStep.ShouldBe(1);
        axis.TextSize.ShouldBe(RegularTextSize);
    }

    [Fact]
    public void NarrowerChart_ShouldShrinkTheDayLabelsBeforeLeavingAnyOut()
    {
        using ViewModelGeneralOverview sut = Create();

        sut.FitXAxisLabels(chartWidth: 540);

        Axis axis = XAxis(sut, DayView);
        axis.ForceStepToMin.ShouldBeTrue();
        axis.TextSize.ShouldBeInRange(10, RegularTextSize - 0.1);
    }

    [Fact]
    public void VeryNarrowChart_ShouldLetTheChartLeaveOutDayLabels()
    {
        using ViewModelGeneralOverview sut = Create();

        sut.FitXAxisLabels(chartWidth: 400);

        Axis axis = XAxis(sut, DayView);
        axis.ForceStepToMin.ShouldBeFalse();
        axis.TextSize.ShouldBe(RegularTextSize);
    }

    [Fact]
    public void WideningTheChartAgain_ShouldRestoreAllDayLabels()
    {
        using ViewModelGeneralOverview sut = Create();
        sut.FitXAxisLabels(chartWidth: 400);

        sut.FitXAxisLabels(chartWidth: 900);

        XAxis(sut, DayView).ForceStepToMin.ShouldBeTrue();
    }
}
