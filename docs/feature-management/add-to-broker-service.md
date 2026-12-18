# Add Feature Management to broker-service in three lines

> **Audience:** Anyone demoing how little code it takes to connect a service to
> Dynatrace Feature Management.

broker-service ships without a feature flag provider. Every flag in it is already
evaluated through [OpenFeature](https://openfeature.dev/), and every evaluation names a
default. Without a provider, each flag returns that default: the problem patterns stay
off, Trading Signals stays `off`, and Order Limit has no limit. After adding the provider,
the problem patterns can be managed in Feature Management. The Trading Signals feature
stays off until you do the optional one-line change below.

Connecting Dynatrace Feature Management takes three lines in two files. Existing flag
evaluation paths stay in place; the optional Trading Signals step below opts that feature
into remote flag values while keeping its default `off`.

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
if (config["DT_FM_SDK_KEY"] is { Length: > 0 } sdkKey) return new DynatraceProvider(sdkKey, new() { ConfigOrigin = config["DT_FM_CONFIG_ORIGIN"] });
```

With an SDK key, broker-service gets its flags from Feature Management and picks up
changes without a restart. Without one, it keeps the code defaults, exactly as before.

`DT_FM_CONFIG_ORIGIN` tells the provider where to fetch flag configuration.
`compose.dev.yaml` already sets it to `https://cdn.hard.us.fm.dynatracelabs.com`, the
environment that holds the demo's flags, so there is nothing to configure. Without the
origin, the provider looks for the flags in the production environment, finds none, and
every flag keeps its default.

## Bonus: release Trading Signals with one line

The starter deliberately defaults Trading Signals to `off`, so the app behaves safely
before the demo. In
`src/Entities/Signals/Service/TradingSignalService.cs`, find:

```csharp
var version = Off;
```

Replace that variable assignment with this OpenFeature evaluation:

```csharp
var version = await pluginManager.GetStringValue(
    Constants.TradingSignals,
    Off,
    accountId.Value.ToString()
);
```

That's one statement change: keep the same variable, but read its value from the
`trading_signals` flag. `Off` remains the fallback if the flag is missing. The account ID
is the targeting key, so you can release `v1` or `v2` to one test account before rolling
it out more broadly. No other code changes; the existing switch below the variable
already handles `off`, `v1`, and `v2`. Build and run the signal tests with
`dotnet test test --filter FullyQualifiedName~TradingSignalTests` from
`src/broker-service/`.

The version-selection tests call `GetSignalsForVersion` directly. They pass both before
and after this optional change, exercising the same `off`/`v1`/`v2` dispatch the service
uses without requiring a live Feature Management connection.

## 3. Run it

1. If the local stack isn't running yet, run `make start` from the repository root.
2. In the Feature Management app, create the flags from
   [Feature Management setup](index.md#1-create-the-flags), then create a server-side SDK key.
3. After making the code changes, export the key and rebuild **only** broker-service from
   the same checkout:

   ```bash
   export DT_FM_SDK_KEY='<your SDK key>'  # the configuration origin is preset
   docker compose -f compose.dev.yaml up -d --no-deps --build --force-recreate broker-service
   ```

   Keep `--no-deps`: `make redeploy services=broker-service` also recreates dependencies,
   including the local database, which clears its price history and can change account IDs.

   On Kubernetes, build and push a broker-service image with the change, then pass the
   key as described in [Give the key to EasyTrade](index.md#3-give-the-key-to-easytrade).
4. Change a broker problem-pattern flag in Feature Management to see the broker
   pick it up. If you made the optional Trading Signals change, set `trading_signals`
   to `v2` for the account you're signed in as and open **Instruments** at
   `http://localhost`. The Buy/Hold/Sell badges update when the flag changes, without
   another rebuild.

If badges are missing, check the broker log for `Get trading signals (v2)`. If the
broker sees `v2` but returns an empty list, each instrument needs at least 26 price
candles before it can show a badge. On a fresh database, wait for `Backfill finished`
in the `background-service` log, then reopen **Instruments**. The broker may still
serve cached prices for up to a minute after backfill. If the database was recreated
while you were signed in, sign out and back in to get the current account ID and
update any flag targeting rule that uses the old ID.

## Where the flags are used

The evaluation paths below already exist in the starter. The three setup lines connect
them to Dynatrace; the optional Trading Signals line opts that feature into live flag
evaluation.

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
