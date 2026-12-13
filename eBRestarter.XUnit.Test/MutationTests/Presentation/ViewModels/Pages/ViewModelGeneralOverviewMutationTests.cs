using System.Collections.Specialized;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using SkiaSharp;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Pages;

[Trait("Category", "Mutation")]
public sealed class ViewModelGeneralOverviewMutationTests
{
    private const int DayView = 1;
    private const int HourView = 0;
    private const int MonthView = 2;
    private const string MonthLabels = "Jan,Feb,Mar,Apr,May,Jun,Jul,Aug,Sep,Oct,Nov,Dec";

    private static readonly GeneralSettings Connected = new() { ApiUsername = "SurfUser", ApiKey = "secret" };
    private static readonly double[] Hourly = Enumerable.Range(1, 24).Select(hour => hour * 10.0).ToArray();
    private static readonly double[] Daily = Enumerable.Range(1, 31).Select(day => day * 100.0).ToArray();
    private static readonly double[] Monthly = Enumerable.Range(1, 12).Select(month => month * 1000.0).ToArray();
    private static readonly EarningsData Earnings = new(Hourly, Daily, Monthly, YearlySum: 5_000_000, MonthlySum: 400_000, TodaySum: 15_000);
    private static readonly IpInfoData IpInfo = new("203.0.113.7", "host.example", "DE", "Germany");

    private readonly IInboundPortEVisitorAccountService _account = Substitute.For<IInboundPortEVisitorAccountService>();
    private readonly QueueingUiDispatcher _dispatcher = new();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 10, 10, 20, 0, TimeSpan.Zero));

    private IInboundPortSettingsStore _store = null!;

    public ViewModelGeneralOverviewMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>() + " {0}");
        _localization.RetrieveString("Chart_MonthsShort").Returns(MonthLabels);
        _localization.RetrieveString("Chart_FakeDataMode").Returns(" (demo)");
        _account.Credentials.Returns(new ApiCredentials("SurfUser", "secret"));
        _account.RetrieveEarningsAsync().Returns(Earnings);
        _account.RetrieveIpInfoAsync().Returns(IpInfo);
    }

    private ImmediateUiDispatcher.ManualTimer Timer => _dispatcher.Timers.ShouldHaveSingleItem();

    private ViewModelGeneralOverview Create(bool isConnected = true)
    {
        if (!isConnected)
        {
            _account.Credentials.Returns((ApiCredentials?)null);
        }

        GeneralSettings settings = new();
        if (isConnected)
        {
            settings = Connected;
        }

        (_store, _) = InMemoryAppConfigRepository.CreateStore(new AppConfig { Settings = settings });

        return new ViewModelGeneralOverview(
            _account,
            _localization,
            NullLogger<ViewModelGeneralOverview>.Instance,
            _navigation,
            _store,
            _time,
            _dispatcher);
    }

    private async Task<ViewModelGeneralOverview> CreateLoadedAsync(bool isConnected = true)
    {
        ViewModelGeneralOverview sut = Create(isConnected);
        await _dispatcher.RunNextAsync();
        return sut;
    }

    private static ColumnSeries<ObservableValue> Column(ViewModelGeneralOverview sut) =>
        sut.Series.ShouldHaveSingleItem().ShouldBeOfType<ColumnSeries<ObservableValue>>();

    private static List<ObservableValue> ChartValues(ViewModelGeneralOverview sut) => Column(sut).Values!.ToList();

    private static double[] ChartNumbers(ViewModelGeneralOverview sut)
    {
        return ChartValues(sut).Select(value => value.Value ?? double.NaN).ToArray();
    }

    private static Axis XAxis(ViewModelGeneralOverview sut, int view)
    {
        sut.SelectedPivotIndex = view;
        return sut.XAxes.ShouldHaveSingleItem().ShouldBeOfType<Axis>();
    }

    private static SKColor ColorOf(object? paint) => paint.ShouldBeOfType<SolidColorPaint>().Color;

    [Fact]
    public void Constructor_ShouldPrepareAnEmptyHourlyChart()
    {
        ViewModelGeneralOverview sut = Create();

        ColumnSeries<ObservableValue> column = Column(sut);
        column.Name.ShouldBe("Chart_SeriesEarnings {0}");
        column.Rx.ShouldBe(5);
        column.Ry.ShouldBe(5);
        ChartNumbers(sut).ShouldBe(new double[24]);
        sut.ClockNextEarningsRefresh.ShouldBeEmpty();
        Timer.IsRunning.ShouldBeTrue();
        Timer.Interval.ShouldBe(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Constructor_ShouldConfigureThePointsAxis()
    {
        ViewModelGeneralOverview sut = Create();

        Axis axis = sut.YAxes.ShouldHaveSingleItem().ShouldBeOfType<Axis>();
        axis.Name.ShouldBe("Chart_YAxisPoints {0}");
        axis.NameTextSize.ShouldBe(12);
        axis.TextSize.ShouldBe(12);
        // Hourly values below 100 still need labels above 0.
        axis.MinStep.ShouldBe(1);
        axis.MinLimit.ShouldBe(0);
        axis.LabelsDensity.ShouldBe(1);
    }

    [Theory]
    [InlineData(HourView, "Chart_XAxisTime {0}")]
    [InlineData(DayView, "Chart_XAxisDay {0}")]
    [InlineData(MonthView, "Chart_XAxisMonth {0}")]
    public void Constructor_ShouldLabelEveryColumnOfEveryXAxis(int view, string expectedName)
    {
        ViewModelGeneralOverview sut = Create();

        Axis axis = XAxis(sut, view);

        axis.Name.ShouldBe(expectedName);
        axis.ForceStepToMin.ShouldBeTrue();
        axis.ShowSeparatorLines.ShouldBeFalse();
        axis.MinStep.ShouldBe(1);
        axis.TextSize.ShouldBe(12);
    }

    [Fact]
    public void Constructor_ShouldUseTheTranslatedMonthAndDayLabels()
    {
        ViewModelGeneralOverview sut = Create();

        XAxis(sut, MonthView).Labels.ShouldBe(MonthLabels.Split(','));
        XAxis(sut, DayView).Labels.ShouldBe(Enumerable.Range(1, 31).Select(day => day.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        XAxis(sut, HourView).Labels.ShouldBeNull();
    }

    [Fact]
    public void Constructor_ShouldFallBackToTheMonthNamesOfTheCulture_WithoutTranslatedMonths()
    {
        using CultureScope culture = CultureScope.Invariant();
        _localization.RetrieveString("Chart_MonthsShort").Returns(string.Empty);

        ViewModelGeneralOverview sut = Create();

        XAxis(sut, MonthView).Labels.ShouldBe(new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" });
    }

    [Fact]
    public async Task Loading_ShouldShowTheConnectionTheSumsAndTheHourlyEarnings()
    {
        using CultureScope culture = CultureScope.Invariant();

        ViewModelGeneralOverview sut = await CreateLoadedAsync();

        sut.IpAddress.ShouldBe("203.0.113.7");
        sut.Host.ShouldBe("host.example");
        sut.CountryCode.ShouldBe("DE");
        sut.CountryName.ShouldBe("Germany");
        sut.EarningsThisDaySum.ShouldBe("15,000");
        sut.EarningsThisMonthSum.ShouldBe("400,000");
        sut.EarningsThisYearSum.ShouldBe("5,000,000");
        ChartNumbers(sut).ShouldBe(Hourly);
        sut.ClockNextEarningsRefresh.ShouldBe("General_NextRefresh 11:05");
    }

    [Fact]
    public async Task Loading_ShouldNotShowTheEarnings_BeforeTheUiThreadTakesThemOver()
    {
        ViewModelGeneralOverview sut = Create();
        await _dispatcher.WaitForPendingAsync();

        sut.SelectedPivotIndex = DayView;
        double[] chartBeforeTakeOver = ChartNumbers(sut);
        _dispatcher.RunPending();

        chartBeforeTakeOver.ShouldBe(new double[24]);
        ChartNumbers(sut).ShouldContain(value => value > 0);
    }

    [Theory]
    [InlineData(11, 3, 0, "11:05")]
    [InlineData(11, 4, 59, "11:05")]
    [InlineData(11, 5, 0, "12:05")]
    [InlineData(11, 30, 0, "12:05")]
    [InlineData(23, 30, 0, "00:05")]
    public async Task Loading_ShouldShowTheNextReloadAtMinuteFive(int hour, int minute, int second, string expected)
    {
        using CultureScope culture = CultureScope.Invariant();
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, hour, minute, second, TimeSpan.Zero));

        ViewModelGeneralOverview sut = await CreateLoadedAsync();

        sut.ClockNextEarningsRefresh.ShouldBe($"General_NextRefresh {expected}");
    }

    [Fact]
    public async Task Loading_ShouldKeepThePlaceholders_WhenTheApiAnswersNothing()
    {
        _account.RetrieveEarningsAsync().Returns((EarningsData?)null);
        _account.RetrieveIpInfoAsync().Returns((IpInfoData?)null);

        ViewModelGeneralOverview sut = await CreateLoadedAsync();

        sut.IpAddress.ShouldBe("-");
        sut.CountryName.ShouldBe("-");
        sut.EarningsThisDaySum.ShouldBe("-");
        sut.EarningsThisYearSum.ShouldBe("-");
        ChartNumbers(sut).ShouldBe(new double[24]);
    }

    [Fact]
    public async Task Loading_ShouldAnnounceNoRefresh_WhenTheApiIsNotConfigured()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync(isConnected: false);

        sut.ClockNextEarningsRefresh.ShouldBeEmpty();
        sut.ChartTitle.ShouldBe("API_isNotEnabled {0}");
    }

    [Theory]
    [InlineData(HourView, "Chart_TitleHourly 03/10/2026")]
    [InlineData(DayView, "Chart_TitleDaily March")]
    [InlineData(MonthView, "Chart_TitleYearly 2026")]
    [InlineData(3, "Chart_TitleOverview {0}")]
    public void ChartTitle_ShouldNameThePeriodOfTheSelectedView(int view, string expectedTitle)
    {
        using CultureScope culture = CultureScope.Invariant();
        ViewModelGeneralOverview sut = Create();

        sut.SelectedPivotIndex = view;

        sut.ChartTitle.ShouldBe(expectedTitle);
    }

    [Theory]
    [InlineData(true, false, "Chart_TitleHourly 03/10/2026")]
    [InlineData(true, true, "Chart_TitleHourly 03/10/2026 (demo)")]
    [InlineData(false, true, "Chart_TitleHourly 03/10/2026 (demo)")]
    [InlineData(false, false, "API_isNotEnabled {0}")]
    public void ChartTitle_ShouldDependOnTheApiAndTheDemoMode(bool isConnected, bool useDemoData, string expectedTitle)
    {
        using CultureScope culture = CultureScope.Invariant();
        ViewModelGeneralOverview sut = Create(isConnected);

        sut.UseScreenshotFakeData = useDemoData;

        sut.ChartTitle.ShouldBe(expectedTitle);
    }

    [Fact]
    public async Task SelectingTheDailyView_ShouldAddTheMissingColumnsAndShowTheDailyEarnings()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        List<NotifyCollectionChangedAction> changes = new();
        ((INotifyCollectionChanged)Column(sut).Values!).CollectionChanged += (_, eventArgs) => changes.Add(eventArgs.Action);

        sut.SelectedPivotIndex = DayView;

        ChartNumbers(sut).ShouldBe(Daily);
        changes.ShouldAllBe(action => action == NotifyCollectionChangedAction.Add);
        changes.Count.ShouldBe(7);
    }

    [Fact]
    public async Task SelectingTheYearlyView_ShouldRemoveTheSurplusColumnsAndShowTheMonthlyEarnings()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();

        sut.SelectedPivotIndex = MonthView;

        ChartNumbers(sut).ShouldBe(Monthly);
    }

    [Fact]
    public async Task SelectingAnUnknownView_ShouldKeepTheLastAxesAndEmptyTheChart()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        Axis monthAxis = XAxis(sut, MonthView);

        sut.SelectedPivotIndex = 3;

        sut.XAxes.ShouldHaveSingleItem().ShouldBeSameAs(monthAxis);
        ChartValues(sut).ShouldBeEmpty();
    }

    [Fact]
    public async Task Reloading_ShouldNotTouchColumnsWhoseValueStaysTheSame()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        int changedColumns = 0;
        foreach (ObservableValue value in ChartValues(sut))
        {
            value.PropertyChanged += (_, _) => changedColumns++;
        }

        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 11, 5, 0, TimeSpan.Zero));
        Timer.Fire();
        await _dispatcher.RunNextAsync();

        changedColumns.ShouldBe(0);
        ChartNumbers(sut).ShouldBe(Hourly);
    }

    [Theory]
    [InlineData(0.00005, 0)]
    [InlineData(0.0001, 0)]
    [InlineData(0.0002, 0.0002)]
    public async Task Loading_ShouldIgnoreChangesOfAtMostTheChartPrecision(double earnings, double expectedValue)
    {
        double[] hourly = new double[24];
        hourly[0] = earnings;
        _account.RetrieveEarningsAsync().Returns(Earnings with { HourlyEarnings = hourly });

        ViewModelGeneralOverview sut = await CreateLoadedAsync();

        ChartNumbers(sut)[0].ShouldBe(expectedValue);
    }

    [Theory]
    [InlineData(HourView, 24, 500, 800)]
    [InlineData(DayView, 31, 12_000, 17_000)]
    [InlineData(MonthView, 12, 500_000, 650_000)]
    public async Task DemoData_ShouldFillEveryColumnWithPlausibleValues(int view, int expectedColumns, double minimum, double maximum)
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        sut.UseScreenshotFakeData = true;
        sut.SelectedPivotIndex = view == HourView ? DayView : HourView;

        sut.SelectedPivotIndex = view;

        double[] values = ChartNumbers(sut);
        values.Length.ShouldBe(expectedColumns);
        values.ShouldAllBe(value => value >= minimum && value <= maximum);
    }

    [Fact]
    public async Task DemoData_ShouldShowDemoSumsAndDemoColumns_InsteadOfTheApiData()
    {
        using CultureScope culture = CultureScope.Invariant();
        ViewModelGeneralOverview sut = Create();
        sut.UseScreenshotFakeData = true;

        await _dispatcher.RunNextAsync();

        sut.EarningsThisDaySum.ShouldBe("16,450");
        sut.EarningsThisMonthSum.ShouldBe("425,800");
        sut.EarningsThisYearSum.ShouldBe("5,120,000");
        ChartNumbers(sut).ShouldAllBe(value => value >= 500 && value <= 800);
    }

    [Fact]
    public async Task RemovingTheCredentials_ShouldResetTheOverview()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        _store.Update(config => config with { Settings = config.Settings.WithoutApiCredentials() });
        _dispatcher.RunPending();

        ChartNumbers(sut).ShouldBe(new double[24]);
        sut.EarningsThisDaySum.ShouldBe("-");
        sut.EarningsThisMonthSum.ShouldBe("-");
        sut.EarningsThisYearSum.ShouldBe("-");
        sut.ClockNextEarningsRefresh.ShouldBeEmpty();
        sut.ChartTitle.ShouldBe("API_isNotEnabled {0}");
        changedProperties.ShouldContain(nameof(ViewModelGeneralOverview.ChartTitle));

        sut.SelectedPivotIndex = DayView;

        ChartNumbers(sut).ShouldBe(new double[24]);
    }

    [Fact]
    public async Task RemovingTheCredentials_ShouldKeepShowingTheDemoData()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        sut.UseScreenshotFakeData = true;

        _store.Update(config => config with { Settings = config.Settings.WithoutApiCredentials() });
        _dispatcher.RunPending();

        ChartNumbers(sut).ShouldAllBe(value => value >= 500 && value <= 800);
    }

    [Fact]
    public async Task AddingCredentials_ShouldLoadTheOverview()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync(isConnected: false);
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        _store.Update(config => config with { Settings = Connected });
        await _dispatcher.RunNextAsync(2);

        changedProperties.ShouldContain(nameof(ViewModelGeneralOverview.ChartTitle));
        sut.ClockNextEarningsRefresh.ShouldNotBeEmpty();
        await _account.Received(2).RetrieveEarningsAsync();
    }

    [Fact]
    public async Task UnrelatedSettingsChange_ShouldNeitherReloadNorRetitleTheOverview()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        _store.Update(config => config with { Settings = config.Settings with { Theme = "Dark" } });
        _dispatcher.RunPending();

        changedProperties.ShouldBeEmpty();
        await _account.Received(1).RetrieveEarningsAsync();
    }

    [Fact]
    public async Task OtherCredentials_ShouldReplaceThePointsOfThePreviousAccount()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        _account.RetrieveEarningsAsync().Returns(new EarningsData(new double[24], new double[31], new double[12], 0, 0, 0));

        _store.Update(config => config with { Settings = config.Settings.WithApiCredentials("OtherUser", "other-secret") });
        _dispatcher.RunPending();

        sut.EarningsThisDaySum.ShouldBe("-");
        ChartNumbers(sut).ShouldBe(new double[24]);
        await _dispatcher.RunNextAsync();
        await _account.Received(2).RetrieveEarningsAsync();
        sut.EarningsThisDaySum.ShouldBe("0");
    }

    [Fact]
    public async Task FailedRetrieval_ShouldKeepTheLastPointsAndSayThatTheRetrievalFailed()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        string daySum = sut.EarningsThisDaySum;
        _account.RetrieveEarningsAsync().Returns((EarningsData?)null);
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 11, 5, 0, TimeSpan.Zero));

        Timer.Fire();
        await _dispatcher.RunNextAsync();

        sut.EarningsThisDaySum.ShouldBe(daySum);
        ChartNumbers(sut).ShouldBe(Hourly);
        sut.ClockNextEarningsRefresh.ShouldStartWith("General_EarningsLoadFailed");

        sut.SelectedPivotIndex = DayView;

        ChartNumbers(sut).ShouldBe(Daily);
    }

    [Fact]
    public async Task LoadedData_ShouldRefreshTheChartTitle()
    {
        ViewModelGeneralOverview sut = Create();
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        await _dispatcher.RunNextAsync();

        changedProperties.ShouldContain(nameof(ViewModelGeneralOverview.ChartTitle));
    }

    [Fact]
    public async Task Tick_ShouldReloadTheEarnings_FiveMinutesAfterTheFullHour()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 11, 5, 0, TimeSpan.Zero));

        Timer.Fire();

        ChartNumbers(sut).ShouldBe(Hourly);
        await _dispatcher.RunNextAsync();
        await _account.Received(2).RetrieveEarningsAsync();
    }

    [Fact]
    public async Task Tick_ShouldEmptyTheChartBeforeReloading_AtMidnight()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 11, 0, 5, 0, TimeSpan.Zero));

        Timer.Fire();

        ChartNumbers(sut).ShouldBe(new double[24]);
        await _dispatcher.RunNextAsync();
        ChartNumbers(sut).ShouldBe(Hourly);
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(4, 59)]
    public async Task Tick_ShouldNotReload_BeforeTheRefreshIsDue(int minute, int second)
    {
        await CreateLoadedAsync();
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 11, minute, second, TimeSpan.Zero));
        Timer.Fire();

        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 12, 5, 0, TimeSpan.Zero));
        Timer.Fire();
        await _dispatcher.RunNextAsync();

        await _account.Received(2).RetrieveEarningsAsync();
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(6, 0)]
    [InlineData(59, 59)]
    public async Task Tick_ShouldReloadOnceAnHour_WhenTheTickAtTheRefreshTimeWasSkipped(int minute, int second)
    {
        await CreateLoadedAsync();
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 11, minute, second, TimeSpan.Zero));
        Timer.Fire();
        await _dispatcher.RunNextAsync();

        Timer.Fire();
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 10, 12, 4, 59, TimeSpan.Zero));
        Timer.Fire();

        await _account.Received(2).RetrieveEarningsAsync();
    }

    [Fact]
    public async Task Tick_ShouldEmptyTheChartBeforeReloading_WhenTheFirstRefreshOfANewDayComesLate()
    {
        ViewModelGeneralOverview sut = await CreateLoadedAsync();
        _time.SetUtcNow(new DateTimeOffset(2026, 3, 11, 8, 0, 0, TimeSpan.Zero));

        Timer.Fire();

        ChartNumbers(sut).ShouldBe(new double[24]);
        await _dispatcher.RunNextAsync();
        ChartNumbers(sut).ShouldBe(Hourly);
    }

    [Fact]
    public void Dispose_ShouldStopTheTimer()
    {
        ViewModelGeneralOverview sut = Create();

        sut.Dispose();

        Timer.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public void ApplyChartPalette_ShouldColorTheColumnsTheSeparatorsAndEveryAxis()
    {
        ViewModelGeneralOverview sut = Create();
        ChartPalette palette = new(SeriesColor: 0xFF112233, LabelColor: 0xFF445566, SeparatorColor: 0xFF778899);

        sut.ApplyChartPalette(palette);

        ColorOf(Column(sut).Fill).ShouldBe(new SKColor(0xFF112233));
        Axis yAxis = sut.YAxes.ShouldHaveSingleItem().ShouldBeOfType<Axis>();
        ColorOf(yAxis.SeparatorsPaint).ShouldBe(new SKColor(0xFF778899));
        yAxis.SeparatorsPaint.ShouldBeOfType<SolidColorPaint>().StrokeThickness.ShouldBe(1);
        ColorOf(yAxis.LabelsPaint).ShouldBe(new SKColor(0xFF445566));
        ColorOf(yAxis.NamePaint).ShouldBe(new SKColor(0xFF445566));
        foreach (int view in new[] { HourView, DayView, MonthView })
        {
            Axis xAxis = XAxis(sut, view);
            ColorOf(xAxis.LabelsPaint).ShouldBe(new SKColor(0xFF445566));
            ColorOf(xAxis.NamePaint).ShouldBe(new SKColor(0xFF445566));
        }
    }

    [Fact]
    public void FitXAxisLabels_ShouldMeasureTheLongestMonthLabel()
    {
        ViewModelGeneralOverview sut = Create();

        sut.FitXAxisLabels(chartWidth: 350);

        Axis axis = XAxis(sut, MonthView);
        axis.ForceStepToMin.ShouldBeTrue();
        axis.TextSize.ShouldBe(18 / (3 * 0.55), tolerance: 0.000001);
    }

    [Fact]
    public void FitXAxisLabels_ShouldStillLabelEveryColumn_WhenTheLabelsFitExactlyInTheMinimumSize()
    {
        ViewModelGeneralOverview sut = Create();

        // (422 - 110) / 24 columns = 13; (13 - 2) / (2 characters * 0.55) = exactly 10, the minimum text size.
        sut.FitXAxisLabels(chartWidth: 422);

        Axis axis = XAxis(sut, HourView);
        axis.ForceStepToMin.ShouldBeTrue();
        axis.TextSize.ShouldBe(10);
    }

    [Fact]
    public void GoToApiLogin_ShouldOpenTheApiTabOfTheOptions()
    {
        ViewModelGeneralOverview sut = Create();

        sut.GoToAPILoginCommand.Execute(null);

        _navigation.Received(1).NavigateTo("Options", 1);
    }
}
