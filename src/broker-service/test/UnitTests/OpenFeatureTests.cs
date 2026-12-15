using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenFeature;
using OpenFeature.Model;
using OpenFeature.Providers.Memory;

namespace EasyTrade.BrokerService.Test.UnitTests;

// OpenFeature's API is a process-wide singleton, so these classes must not run in parallel.
[Collection("OpenFeature")]
public class OpenFeatureTests : IAsyncLifetime
{
    // OpenFeature's API is a process-wide singleton: reset it around every test.
    public Task InitializeAsync() => Api.Instance.ShutdownAsync();

    public Task DisposeAsync() => Api.Instance.ShutdownAsync();

    [Fact]
    public async Task GetPluginState_FlagOn_ReturnsTrue()
    {
        var pluginManager = await BuildPluginManager(WithFlag(Constants.DbNotResponding, true));

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, false);

        Assert.True(value);
    }

    [Fact]
    public async Task GetPluginState_FlagOff_ReturnsFalse()
    {
        var pluginManager = await BuildPluginManager(WithFlag(Constants.DbNotResponding, false));

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, true);

        Assert.False(value);
    }

    [Fact]
    public async Task GetPluginState_FlagMissing_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(
            new InMemoryProvider(new Dictionary<string, Flag>())
        );

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, true);

        Assert.True(value);
    }

    [Fact]
    public async Task GetPluginState_NoProvider_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(provider: null);

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, true);

        Assert.True(value);
    }

    [Fact]
    public async Task GetStringValue_FlagSet_ReturnsVariantValue()
    {
        var pluginManager = await BuildPluginManager(
            WithStringFlag(Constants.TradingSignals, _ => "v2")
        );

        var value = await pluginManager.GetStringValue(Constants.TradingSignals, "off");

        Assert.Equal("v2", value);
    }

    [Fact]
    public async Task GetStringValue_FlagMissing_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(
            new InMemoryProvider(new Dictionary<string, Flag>())
        );

        var value = await pluginManager.GetStringValue(Constants.TradingSignals, "off");

        Assert.Equal("off", value);
    }

    [Fact]
    public async Task GetStringValue_WithTargetingKey_ServesVariantForThatKey()
    {
        var pluginManager = await BuildPluginManager(
            WithStringFlag(
                Constants.TradingSignals,
                context => context.TargetingKey == "account-a" ? "v1" : "v2"
            )
        );

        var forA = await pluginManager.GetStringValue(Constants.TradingSignals, "off", "account-a");
        var forB = await pluginManager.GetStringValue(Constants.TradingSignals, "off", "account-b");

        Assert.Equal(("v1", "v2"), (forA, forB));
    }

    [Fact]
    public async Task GetNumberValue_FlagSet_ReturnsValue()
    {
        var pluginManager = await BuildPluginManager(
            WithNumberFlag(Constants.QuickBuyOrderLimit, _ => "low")
        );

        var value = await pluginManager.GetNumberValue(
            Constants.QuickBuyOrderLimit,
            double.PositiveInfinity
        );

        Assert.Equal(100, value);
    }

    [Fact]
    public async Task GetNumberValue_FlagMissing_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(
            new InMemoryProvider(new Dictionary<string, Flag>())
        );

        var value = await pluginManager.GetNumberValue(
            Constants.QuickBuyOrderLimit,
            double.PositiveInfinity
        );

        Assert.Equal(double.PositiveInfinity, value);
    }

    [Fact]
    public async Task GetNumberValue_WithTargetingKey_ServesValueForThatKey()
    {
        var pluginManager = await BuildPluginManager(
            WithNumberFlag(
                Constants.QuickBuyOrderLimit,
                context => context.TargetingKey == "account-a" ? "low" : "high"
            )
        );

        var forA = await pluginManager.GetNumberValue(Constants.QuickBuyOrderLimit, 0, "account-a");
        var forB = await pluginManager.GetNumberValue(Constants.QuickBuyOrderLimit, 0, "account-b");

        Assert.Equal((100d, 100_000d), (forA, forB));
    }

    [Fact]
    public void FromConfiguration_EnvFlagSetNoSdkKey_ReturnsNoProvider()
    {
        // ENABLE_* variables no longer turn broker-service's flags on.
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ENABLE_HIGH_CPU_USAGE"] = "true" }
            )
            .Build();

        var provider = FeatureManagementProvider.FromConfiguration(
            config,
            NullLoggerFactory.Instance
        );

        Assert.Null(provider);
    }

    [Fact]
    public async Task GetStringValue_NoProvider_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(provider: null);

        var value = await pluginManager.GetStringValue(
            Constants.TradingSignals,
            "off",
            "account-a"
        );

        Assert.Equal("off", value);
    }

    [Fact]
    public async Task GetNumberValue_NoProvider_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(provider: null);

        var value = await pluginManager.GetNumberValue(
            Constants.QuickBuyOrderLimit,
            double.PositiveInfinity,
            "account-a"
        );

        Assert.Equal(double.PositiveInfinity, value);
    }

    [Fact]
    public async Task SupportsLiveUpdates_ProviderSet_True()
    {
        var pluginManager = await BuildPluginManager(WithFlag(Constants.HighCpuUsage, false));

        Assert.True(pluginManager.SupportsLiveUpdates);
    }

    [Fact]
    public async Task SupportsLiveUpdates_NoProvider_False()
    {
        var pluginManager = await BuildPluginManager(provider: null);

        Assert.False(pluginManager.SupportsLiveUpdates);
    }

    [Fact]
    public async Task FlagsChanged_ProviderConfigurationChanged_RaisedWithChangedFlags()
    {
        var provider = WithFlag(Constants.HighCpuUsage, false);
        var pluginManager = await BuildPluginManager(provider);
        var changed = new TaskCompletionSource<IReadOnlyList<string>>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        pluginManager.FlagsChanged += flags => changed.TrySetResult(flags);

        await provider.UpdateFlagsAsync(
            new Dictionary<string, Flag>
            {
                [Constants.TradingSignals] = new Flag<string>(
                    new Dictionary<string, string> { ["v1"] = "v1" },
                    "v1"
                ),
            }
        );
        var flags = await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Contains(Constants.TradingSignals, flags);
    }

    [Fact]
    public async Task ConfigurationVersion_ProviderConfigurationChanged_CountedBeforeListenersRun()
    {
        var provider = WithFlag(Constants.HighCpuUsage, false);
        var pluginManager = await BuildPluginManager(provider);
        var seen = new TaskCompletionSource<long>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        pluginManager.FlagsChanged += _ => seen.TrySetResult(pluginManager.ConfigurationVersion);

        await provider.UpdateFlagsAsync(new Dictionary<string, Flag>());
        var version = await seen.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, version);
    }

    [Fact]
    public void FromConfiguration_SdkKeyWithSurroundingWhitespace_ReturnsDynatraceProvider()
    {
        // A key pasted into a secret often ends in a newline.
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration($" {FakeSdkKey}\n"),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    [Fact]
    public void FromConfiguration_OriginWithSurroundingWhitespace_ReturnsDynatraceProvider()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(
                FakeSdkKey,
                (Constants.FeatureManagementConfigOrigin, " https://config.example.com\n"),
                (Constants.FeatureManagementMetricsOrigin, " https://metrics.example.com\n")
            ),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    private static InMemoryProvider WithFlag(string key, bool enabled) =>
        new(
            new Dictionary<string, Flag>
            {
                [key] = new Flag<bool>(
                    new Dictionary<string, bool> { ["on"] = true, ["off"] = false },
                    enabled ? "on" : "off"
                ),
            }
        );

    // Variants named after their values (off, v1, v2); the evaluator picks one per context.
    private static InMemoryProvider WithStringFlag(
        string key,
        Func<EvaluationContext, string> variantFor
    ) =>
        new(
            new Dictionary<string, Flag>
            {
                [key] = new Flag<string>(
                    new Dictionary<string, string>
                    {
                        ["off"] = "off",
                        ["v1"] = "v1",
                        ["v2"] = "v2",
                    },
                    "off",
                    variantFor
                ),
            }
        );

    private static InMemoryProvider WithNumberFlag(
        string key,
        Func<EvaluationContext, string> variantFor
    ) =>
        new(
            new Dictionary<string, Flag>
            {
                [key] = new Flag<double>(
                    new Dictionary<string, double> { ["low"] = 100, ["high"] = 100_000 },
                    "low",
                    variantFor
                ),
            }
        );

    // An in-memory provider stands in for Dynatrace Feature Management.
    private static async Task<IPluginManager> BuildPluginManager(FeatureProvider? provider)
    {
        var manager = new PluginManager(provider, NullLogger<PluginManager>.Instance);
        await manager.InitializeAsync();
        return manager;
    }
}
