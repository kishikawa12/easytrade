using OpenFeature;

namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

public static class FeatureManagementProvider
{
    /// <summary>
    /// Chooses where broker-service's flag values come from. With no provider, every flag
    /// evaluation returns the default written at its call site, so all problem patterns and
    /// use cases stay off. To connect Dynatrace Feature Management, follow
    /// docs/feature-management/add-to-broker-service.md.
    /// </summary>
    public static FeatureProvider? FromConfiguration(
        IConfiguration config,
        ILoggerFactory loggerFactory
    )
    {
        // Add Dynatrace Feature Management here.

        loggerFactory
            .CreateLogger(typeof(FeatureManagementProvider))
            .LogInformation("No feature flag provider configured; flags use their code defaults");
        return null;
    }
}
