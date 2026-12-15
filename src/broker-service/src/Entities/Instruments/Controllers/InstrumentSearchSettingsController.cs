using EasyTrade.BrokerService.ExceptionHandling;
using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using Microsoft.AspNetCore.Mvc;

namespace EasyTrade.BrokerService.Entities.Instruments.Controllers;

public sealed record InstrumentSearchSettings(bool Enabled, int MinChars, int DelayMs, bool Async);

[ApiController]
[Route("v1/instrument/search-settings")]
[TypeFilter(typeof(BrokerExceptionFilter))]
public class InstrumentSearchSettingsController(
    IPluginManager flags,
    ILogger<InstrumentSearchSettingsController> logger
) : ControllerBase
{
    private const int DefaultMinChars = 1;
    private const int DefaultDelayMs = 300;
    private const bool DefaultAsync = true;

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<InstrumentSearchSettings> GetSettings([FromQuery] Guid? accountId = null)
    {
        var targetingKey = accountId?.ToString();
        var enabled = await flags.GetBooleanValue(
            Constants.InstrumentSearchEnabled,
            false,
            targetingKey
        );
        if (!enabled)
        {
            return new(false, DefaultMinChars, DefaultDelayMs, DefaultAsync);
        }

        var minChars = await GetValidNumber(
            Constants.InstrumentSearchMinChars,
            DefaultMinChars,
            targetingKey,
            min: 1
        );
        var delayMs = await GetValidNumber(
            Constants.InstrumentSearchDelayMs,
            DefaultDelayMs,
            targetingKey,
            min: 0
        );
        var asyncSearch = await flags.GetBooleanValue(
            Constants.InstrumentSearchAsync,
            DefaultAsync,
            targetingKey
        );
        return new(true, minChars, delayMs, asyncSearch);
    }

    private async Task<int> GetValidNumber(
        string flagKey,
        int defaultValue,
        string? targetingKey,
        int min
    )
    {
        var value = await flags.GetNumberValue(flagKey, defaultValue, targetingKey);
        if (value >= min && value <= int.MaxValue && value == Math.Truncate(value))
        {
            return (int)value;
        }

        logger.LogWarning(
            "Invalid value {Value} for feature flag {FlagKey}; using default {Fallback}",
            value,
            flagKey,
            defaultValue
        );
        return defaultValue;
    }
}
