using OpenFeature;

namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

public static class FeatureManagementProvider
{
    /// <summary>
    /// Chooses where flag values come from. Out of the box, broker-service reads static
    /// values from the ENABLE_* variables once at startup. To connect Dynatrace Feature
    /// Management, see docs/feature-management/add-to-broker-service.md.
    /// </summary>
    public static FeatureProvider FromConfiguration(
        IConfiguration config,
        ILoggerFactory loggerFactory
    )
    {
        // Add Dynatrace Feature Management here.

        var logger = loggerFactory.CreateLogger(typeof(FeatureManagementProvider));
        var envFlags = EnvironmentFlags.Read(config, logger);
        var enabled = string.Join(", ", EnvironmentFlags.EnabledVariables(envFlags));
        logger.LogInformation(
            "Feature flags come from ENABLE_* environment variables (enabled: {Enabled})",
            enabled.Length > 0 ? enabled : "none"
        );
        return EnvironmentFlags.CreateProvider(envFlags);
    }
}
