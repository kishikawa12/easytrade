# Instruments Search

Release a search field, then adjust when it starts filtering and how quickly the results appear.
The broker evaluates these flags using the account ID as the targeting key.

| Flag key | Type | Default | What it does |
|---|---|---|---|
| `config-instruments-filter` | Boolean | `false` | Shows or hides the Instruments search field. |
| `instruments-min-characters` | Number | `1` | Minimum number of characters after trimming spaces. Try `3`. |
| `instruments-filter-speed` | Number | `300` | Simulated result delay in milliseconds. Try `0` or `1200`. |
| `instruments-async` | Boolean | `true` | Shows an inline spinner and allows typing; `false` blocks the page with a spinner until search finishes. |

Search matches the existing cards by name or ticker, ignoring case. Each qualifying keystroke
has its own delay: another keystroke does not restart that timer. Clearing the field or typing
fewer than the minimum number of characters restores the full list immediately. The delay is
only in the browser; no search request goes to the broker.

## Run the demo

broker-service ships without the Dynatrace provider, so first
[add Feature Management in three lines](../feature-management/add-to-broker-service.md). Then deploy
with an SDK key for a [test Feature Management environment](../feature-management/index.md).
Create the flags above. Keep the Instruments page open throughout; allow about 10 seconds for each
flag change to reach the page, independently of the search delay.

1. Start with search disabled. The Instruments page shows all cards and no search field.
2. Set `config-instruments-filter` to `true`. Type `t`: the list narrows after 300 ms.
3. Set `instruments-min-characters` to `3`. With `t` or `tr` the full list stays visible. Type `tra`
   to find matches such as EasyTravel after 300 ms.
4. Set `instruments-filter-speed` to `0` and edit the query. The results update immediately.
   Set it to `1200` and edit again to see the longer lag.
5. With the delay still at `1200`, set `instruments-async` to `false` and type a qualifying query.
   The spinner blocks the page until results arrive, then focus returns to the search field.
   Set it to `true` and try again: the inline spinner leaves the page usable.
6. Set `config-instruments-filter` back to `false`. The field disappears and the full list returns.

Use the **Effective instrument search settings for account** request in
[`broker-service.http`](../../src/broker-service/broker-service.http) to check the broker's
resolved settings. Without the provider, without an SDK key, or with the search flag disabled, it returns
`{"enabled":false,"minChars":1,"delayMs":300,"async":true}`. The two numeric flags accept whole values up to
2,147,483,647. A minimum less than `1`, a negative delay, or any other invalid value uses that
flag's default.
