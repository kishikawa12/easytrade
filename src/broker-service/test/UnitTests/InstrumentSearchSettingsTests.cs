using EasyTrade.BrokerService.Entities.Instruments.Controllers;
using EasyTrade.BrokerService.Test.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace EasyTrade.BrokerService.Test.UnitTests;

public class InstrumentSearchSettingsTests
{
    [Fact]
    public async Task GetSettings_NoConfiguration_ReturnsDisabledDefaults()
    {
        var flags = new FakePluginManager
        {
            NumberValue = (_, _) => throw new InvalidOperationException("Search is disabled"),
        };
        var controller = BuildController(flags);

        var settings = await controller.GetSettings();

        Assert.Equal(new InstrumentSearchSettings(false, 1, 300), settings);
    }

    [Fact]
    public async Task GetSettings_FlagsConfiguredForAccount_ReturnsTargetedValues()
    {
        var accountId = Guid.NewGuid();
        var targetingKey = accountId.ToString();
        var flags = new FakePluginManager
        {
            BooleanValue = (flagKey, target) =>
                (flagKey, target) == ("instrument_search_enabled", targetingKey) ? true : null,
            NumberValue = (flagKey, target) =>
                (flagKey, target) switch
                {
                    ("instrument_search_min_chars", var key) when key == targetingKey => 3,
                    ("instrument_search_delay_ms", var key) when key == targetingKey => 0,
                    _ => null,
                },
        };
        var controller = BuildController(flags);

        var settings = await controller.GetSettings(accountId);

        Assert.Equal(new InstrumentSearchSettings(true, 3, 0), settings);
    }

    [Fact]
    public async Task GetSettings_NoNumericFlags_ReturnsEnabledDefaults()
    {
        var flags = new FakePluginManager { BooleanValue = (_, _) => true };
        var controller = BuildController(flags);

        var settings = await controller.GetSettings();

        Assert.Equal(new InstrumentSearchSettings(true, 1, 300), settings);
    }

    [Theory]
    [InlineData(-1d)]
    [InlineData(1.5d)]
    [InlineData(2147483648d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public async Task GetSettings_InvalidNumericFlags_ReturnsNumericDefaults(double value)
    {
        var flags = new FakePluginManager
        {
            BooleanValue = (_, _) => true,
            NumberValue = (_, _) => value,
        };
        var controller = BuildController(flags);

        var settings = await controller.GetSettings();

        Assert.Equal(new InstrumentSearchSettings(true, 1, 300), settings);
    }

    [Fact]
    public async Task GetSettings_ZeroMinimum_FallsBackOnlyForMinimum()
    {
        var flags = new FakePluginManager
        {
            BooleanValue = (_, _) => true,
            NumberValue = (_, _) => 0,
        };
        var controller = BuildController(flags);

        var settings = await controller.GetSettings();

        Assert.Equal(new InstrumentSearchSettings(true, 1, 0), settings);
    }

    private static InstrumentSearchSettingsController BuildController(FakePluginManager flags) =>
        new(flags, NullLogger<InstrumentSearchSettingsController>.Instance);
}
