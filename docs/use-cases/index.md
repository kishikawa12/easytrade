# Feature Management use cases

> **Audience:** Anyone demoing Dynatrace Feature Management with EasyTrade.

[Problem patterns](../problem-patterns/index.md) inject faults. The use cases here show
everyday feature-flag work instead: releasing a feature, rolling it back, and shipping a
fix, while Dynatrace shows the effect of each flag change.

Each use case has its own flags. Create them in Feature Management next to the
problem-pattern flags; see [Feature Management setup](../feature-management/index.md).

| Use case | Flag key | Shows |
|---|---|---|
| [Trading Signals](trading-signals.md) | `trading_signals` | A release that slows the Instruments page down, the rollback, and the fixed release |
| [Order Limit](order-limit.md) | `quick_buy_order_limit` | A wrong value in a flag that rejects quick buys while the service looks healthy, and the fix |
| [Instruments Search](instrument-search.md) | `instrument_search_enabled`, `instrument_search_min_chars`, `instrument_search_delay_ms` | A feature launch and live changes to search behavior without a redeploy |
