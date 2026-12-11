using System.Globalization;
using Dynatrace.OneAgent.Sdk.Api;
using OpenFeature;
using OpenFeature.Model;

namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

/// <summary>
/// Temporary stand-in for a OneAgent OpenFeature sensor, which doesn't exist for .NET yet:
/// records the value of every string and number flag evaluated while serving a request as a
/// custom request attribute <c>feature_flag.&lt;flag key&gt;</c> (for example
/// <c>feature_flag.trading_signals = v1</c> or <c>feature_flag.quick_buy_order_limit = 100</c>),
/// so Dynatrace can tell which variant or value a request got. Boolean flags (the problem patterns) are evaluated on every request and
/// are not recorded. Delete this hook once the sensor reports flag evaluations itself.
/// Without OneAgent the call does nothing.
/// </summary>
public class FeatureFlagRequestAttributeHook(
    Action<string, string>? setAttribute = null,
    ILogger? logger = null
) : Hook
{
    public const string AttributePrefix = "feature_flag.";

    private static readonly IOneAgentSdk OneAgentSdk = OneAgentSdkFactory.CreateInstance();

    private readonly Action<string, string> _setAttribute =
        setAttribute ?? ((key, value) => OneAgentSdk.AddCustomRequestAttribute(key, value));

    private int _loggedFirstUse;

    /// <summary>
    /// State of the OneAgent SDK: ACTIVE when OneAgent is attached to this process. The
    /// agent can attach shortly after startup, so the state can change.
    /// </summary>
    public static string SdkState => OneAgentSdk.CurrentState.ToString();

    public override ValueTask AfterAsync<T>(
        HookContext<T> context,
        FlagEvaluationDetails<T> details,
        IReadOnlyDictionary<string, object>? hints = null,
        CancellationToken cancellationToken = default
    )
    {
        var value = details.Value switch
        {
            string text => text,
            double number => number.ToString(CultureInfo.InvariantCulture),
            _ => null,
        };
        if (value is not null)
        {
            var key = AttributePrefix + details.FlagKey;
            _setAttribute(key, value);
            // Once, to confirm in the logs that the hook runs and what state the SDK is in.
            if (
                Interlocked.Exchange(ref _loggedFirstUse, 1) == 0
                && logger?.IsEnabled(LogLevel.Information) == true
            )
            {
                logger.LogInformation(
                    "Recording flag values as request attributes, first {Key}={Value} (OneAgent SDK state: {State})",
                    key,
                    value,
                    SdkState
                );
            }
        }
        return ValueTask.CompletedTask;
    }
}
