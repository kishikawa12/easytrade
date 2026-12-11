using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using Microsoft.Extensions.Logging.Abstractions;
using OpenFeature;
using OpenFeature.Model;
using OpenFeature.Providers.Memory;

namespace EasyTrade.BrokerService.Test.UnitTests;

// OpenFeature's API is a process-wide singleton, so these classes must not run in parallel.
[Collection("OpenFeature")]
public class FeatureFlagRequestAttributeHookTests : IAsyncLifetime
{
    // OpenFeature's API is a process-wide singleton: reset it around every test.
    public Task InitializeAsync() => Api.Instance.ShutdownAsync();

    public Task DisposeAsync() => Api.Instance.ShutdownAsync();

    [Fact]
    public async Task StringFlagEvaluated_RecordsItsValueAsFeatureFlagAttribute()
    {
        var recorded = new List<(string Key, string Value)>();
        var client = await ClientWithHook(recorded);

        await client.GetStringValueAsync(Constants.TradingSignals, "off");

        Assert.Equal([("feature_flag.trading_signals", "v1")], recorded);
    }

    [Fact]
    public async Task NumberFlagEvaluated_RecordsItsValueAsFeatureFlagAttribute()
    {
        var recorded = new List<(string Key, string Value)>();
        var client = await ClientWithHook(recorded);

        await client.GetDoubleValueAsync(Constants.QuickBuyOrderLimit, 0);

        Assert.Equal([("feature_flag.quick_buy_order_limit", "100.5")], recorded);
    }

    [Fact]
    public async Task BooleanFlagEvaluated_RecordsNothing()
    {
        var recorded = new List<(string Key, string Value)>();
        var client = await ClientWithHook(recorded);

        await client.GetBooleanValueAsync(Constants.HighCpuUsage, false);

        Assert.Empty(recorded);
    }

    [Fact]
    public async Task PluginManagerInitialized_RegistersTheHook()
    {
        // Without OneAgent the SDK call does nothing; this only proves that evaluating a
        // string flag through the plugin manager doesn't fail with the hook registered.
        // String flags are only evaluated with Feature Management, which the in-memory
        // provider stands in for.
        var pluginManager = new PluginManager(
            new InMemoryProvider(
                new Dictionary<string, Flag>
                {
                    [Constants.TradingSignals] = new Flag<string>(
                        new Dictionary<string, string> { ["v1"] = "v1" },
                        "v1"
                    ),
                }
            ),
            NullLogger<PluginManager>.Instance,
            featureManagement: true
        );
        await pluginManager.InitializeAsync();

        var value = await pluginManager.GetStringValue(Constants.TradingSignals, "off");

        Assert.Equal("v1", value);
    }

    private static async Task<FeatureClient> ClientWithHook(
        List<(string Key, string Value)> recorded
    )
    {
        await Api.Instance.SetProviderAsync(
            new InMemoryProvider(
                new Dictionary<string, Flag>
                {
                    [Constants.TradingSignals] = new Flag<string>(
                        new Dictionary<string, string> { ["v1"] = "v1" },
                        "v1"
                    ),
                    [Constants.QuickBuyOrderLimit] = new Flag<double>(
                        new Dictionary<string, double> { ["limit"] = 100.5 },
                        "limit"
                    ),
                    [Constants.HighCpuUsage] = new Flag<bool>(
                        new Dictionary<string, bool> { ["on"] = true },
                        "on"
                    ),
                }
            )
        );
        Api.Instance.AddHooks(
            new FeatureFlagRequestAttributeHook((key, value) => recorded.Add((key, value)))
        );
        return Api.Instance.GetClient();
    }
}
