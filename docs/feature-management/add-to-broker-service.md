# Add Feature Management to broker-service in three lines

> **Audience:** Anyone demoing how little code it takes to connect a service to
> Dynatrace Feature Management.

broker-service ships without the Dynatrace provider. It already evaluates every flag
through [OpenFeature](https://openfeature.dev/), but the flag values come from
`ENABLE_*` environment variables read once at startup, and the use-case flags keep
their defaults. On the Instruments page, that means no search field.

Three lines swap in Dynatrace Feature Management. No other code changes.

## 1. Add the provider package

In `src/broker-service/src/BrokerService.csproj`, add this line to the `ItemGroup` with
the other `PackageReference` entries:

```xml
<PackageReference Include="Dynatrace.OpenFeature" Version="0.1.0-alpha" />
```

## 2. Register the provider

In `src/broker-service/src/ProblemPatterns/OpenFeature/FeatureManagementProvider.cs`,
add the import at the top of the file:

```csharp
using Dynatrace.OpenFeature;
```

Then add this line under `// Add Dynatrace Feature Management here.`:

```csharp
if (config["DT_FM_SDK_KEY"] is { Length: > 0 } sdkKey) return new DynatraceProvider(sdkKey);
```

With an SDK key, the broker now gets its flags from Feature Management and picks up
changes without a restart. Without one, it behaves exactly as before.

## 3. Run it

1. In the Feature Management app, create the Boolean flag `config-instruments-filter`
   (default `false`), then create a server-side SDK key. See
   [Feature Management setup](index.md) for all the flags.
2. Export the key and rebuild broker-service:

   ```bash
   export DT_FM_SDK_KEY='<your SDK key>'
   make start                                   # first time
   make redeploy services=broker-service        # stack already running
   ```

   On Kubernetes, rebuild the broker-service image and pass the key as described in
   [Give the key to EasyTrade](index.md#3-give-the-key-to-easytrade).
3. Open the Instruments page, then turn `config-instruments-filter` on. The search field
   appears within about 10 seconds, with no reload. Continue with the
   [Instruments Search demo](../use-cases/instrument-search.md#run-the-demo).

If your environment needs a custom configuration origin, pass it as an option:
`new DynatraceProvider(sdkKey, new() { ConfigOrigin = config["DT_FM_CONFIG_ORIGIN"] })`.
