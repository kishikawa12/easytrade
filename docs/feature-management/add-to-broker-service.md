# Add Feature Management to broker-service in three lines

> **Audience:** Anyone demoing how little code it takes to connect a service to
> Dynatrace Feature Management.

broker-service ships without a feature flag provider. Every flag in it is already
evaluated through [OpenFeature](https://openfeature.dev/), and every evaluation names a
default. Without a provider, each flag returns that default: the problem patterns stay
off, Trading Signals stays `off`, and Order Limit has no limit.

Adding Dynatrace Feature Management takes three lines in two files. No call sites change.

## 1. Add the provider package

In `src/broker-service/src/BrokerService.csproj`, add this line to the `ItemGroup` with
the other `PackageReference` entries:

```xml
<PackageReference Include="Dynatrace.OpenFeature" Version="0.1.0-alpha" />
```

## 2. Register the provider

Open `src/broker-service/src/ProblemPatterns/OpenFeature/FeatureManagementProvider.cs`.
Add the import at the top of the file:

```csharp
using Dynatrace.OpenFeature;
```

Then add this line under `// Add Dynatrace Feature Management here.`:

```csharp
if (config["DT_FM_SDK_KEY"] is { Length: > 0 } sdkKey) return new DynatraceProvider(sdkKey);
```

With an SDK key, broker-service gets its flags from Feature Management and picks up
changes without a restart. Without one, it keeps the code defaults, exactly as before.

## 3. Run it

1. In the Feature Management app, create the flags from
   [Feature Management setup](index.md#1-create-the-flags), then create a server-side SDK key.
2. Export the key and rebuild broker-service:

   ```bash
   export DT_FM_SDK_KEY='<your SDK key>'
   make start                                   # first time
   make redeploy services=broker-service        # stack already running
   ```

   On Kubernetes, build and push a broker-service image with the change, then pass the
   key as described in [Give the key to EasyTrade](index.md#3-give-the-key-to-easytrade).
3. Change a flag in the Feature Management app. broker-service picks it up within about
   10 seconds. For example, set `trading_signals` to `v2` and the Buy/Hold/Sell badges
   appear on the Instruments page without a reload.

If your environment needs a custom configuration origin, pass it as an option:
`new DynatraceProvider(sdkKey, new() { ConfigOrigin = config["DT_FM_CONFIG_ORIGIN"] })`.

## Where the flags are used

Everything below works unchanged before and after the three lines. Only the provider
behind it changes.

**Startup.** `src/Helpers/BrokerServiceDependencyExtension.cs` (`AddProblemPatternsDependency`)
passes the provider from `FeatureManagementProvider.FromConfiguration` to `PluginManager`.
`PluginManager.InitializeAsync` (`src/ProblemPatterns/OpenFeature/PluginManager.cs`)
registers it with OpenFeature, waits up to 5 seconds for the first flag configuration,
and listens for configuration changes.

**Evaluation.** `IPluginManager` wraps the OpenFeature client. Each call passes the flag
key, the value to use when there is no flag, and, for the use cases, the account ID as
the targeting key:

| Feature | Flag key | Type | Call site | Default |
|---|---|---|---|---|
| [DbNotResponding](../problem-patterns/db-not-responding.md) | `db_not_responding` | Boolean | `src/ProblemPatterns/DbNotResponding/TradeRepositoryWithDbNotResponding.cs` | `false` |
| [HighCpuUsage](../problem-patterns/high-cpu-usage.md) | `high_cpu_usage` | Boolean | `src/ProblemPatterns/HighCpuUsage/HighCpuUsageMiddleware.cs` | `false` |
| [CreditCardValidation](../problem-patterns/credit-card-validation.md) | `credit_card_validation` | Boolean | `src/Middleware/CreditCardValidation/CreditCardValidationMiddleware.cs` | `false` |
| [Trading Signals](../use-cases/trading-signals.md) | `trading_signals` | String | `src/Entities/Signals/Service/TradingSignalService.cs` | `off` |
| [Order Limit](../use-cases/order-limit.md) | `quick_buy_order_limit` | Number | `src/Entities/Trades/Service/TradeService.cs` (`EnforceOrderLimit`) | no limit |

For example, the order limit:

```csharp
var limit = await pluginManager.GetNumberValue(
    Constants.QuickBuyOrderLimit,
    double.PositiveInfinity,
    accountId.ToString()
);
```

**Live updates.** `src/Entities/FeatureFlags/FlagChangeStream.cs` subscribes to
`IPluginManager.FlagsChanged` and relays each change to the browser as a server-sent
event on `GET /v1/feature-flags/events`, so the Instruments page reloads its signals.
Without a provider, the stream sends a single `flags-unsupported` event and ends.

All paths are relative to `src/broker-service/`. The flag keys are in
`src/Helpers/Constants.cs`.

## Other services

`background-service`, `credit-card-order-service` and `offer-service` still ship with
the Dynatrace provider and their `ENABLE_*` fallback. See
[Feature Management setup](index.md).
