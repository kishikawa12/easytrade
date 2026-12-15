import { useQuery, useQueryClient } from "@tanstack/react-query"
import { useCallback, useEffect, useMemo } from "react"
import { getInstrumentSearchSettings } from "../../api/featureFlags"
import InstrumentsGrid from "../../components/instrument/InstrumentsGrid"
import { PageSpinner } from "../../components/PageSpinner"
import { useAuthUser } from "../../contexts/UserContext/context"
import { FlagChange, useFlagChanges } from "../../hooks/useFlagChanges"
import { useInstrumentFilter } from "../../hooks/useInstrumentFilter"
import { useInstrumentsQuery } from "../../hooks/useInstruments"
import {
    TRADING_SIGNALS_FLAG,
    useTradingSignalsQuery,
} from "../../hooks/useTradingSignals"
import { instrumentSearchKeys, signalKeys } from "../../utils/queryKeys"

const INSTRUMENT_SEARCH_FLAGS = [
    "instrument_search_enabled",
    "instrument_search_min_chars",
    "instrument_search_delay_ms",
]

export default function InstrumentsPage() {
    const { userId } = useAuthUser()
    const queryClient = useQueryClient()
    const { data: instruments } = useInstrumentsQuery(userId)
    // The page waits for the trading signals, so a slow trading_signals release slows
    // down the whole page. With the flag off the broker answers immediately.
    const {
        data: tradingSignals,
        isPending: signalsPending,
        error: signalsError,
    } = useTradingSignalsQuery(userId)

    const {
        data: searchSettings,
        error: searchSettingsError,
        isError: searchSettingsFailed,
    } = useQuery({
        queryKey: instrumentSearchKeys.byUser(userId),
        queryFn: () => getInstrumentSearchSettings(userId),
        staleTime: 0,
        retry: false,
    })
    const searchEnabled =
        searchSettings?.enabled === true && !searchSettingsFailed
    const { query, updateQuery, appliedQuery } = useInstrumentFilter(
        searchEnabled,
        searchSettings?.minChars ?? 1,
        searchSettings?.delayMs ?? 300
    )

    // When trading_signals changes in Feature Management, reload the signals as if the
    // page had just been opened: the spinner shows for as long as the new variant takes.
    // When it's unclear which flag changed, refresh them in the background instead and
    // keep showing the current ones: it's most likely another flag.
    const onFlagChange = useCallback(
        (changedFlags: FlagChange) => {
            if (
                !changedFlags ||
                INSTRUMENT_SEARCH_FLAGS.some((key) =>
                    changedFlags.includes(key)
                )
            ) {
                void queryClient.invalidateQueries({
                    queryKey: instrumentSearchKeys.byUser(userId),
                })
            }

            const queryKey = signalKeys.byUser(userId)
            if (changedFlags?.includes(TRADING_SIGNALS_FLAG)) {
                void queryClient.resetQueries({ queryKey })
            } else if (!changedFlags) {
                void queryClient.invalidateQueries({ queryKey })
            }
        },
        [queryClient, userId]
    )
    useFlagChanges(onFlagChange)

    useEffect(() => {
        if (signalsError) {
            console.error("[tradingSignals] failed", signalsError)
        }
    }, [signalsError])

    useEffect(() => {
        if (searchSettingsError) {
            console.error("[instrumentSearch] failed", searchSettingsError)
        }
    }, [searchSettingsError])

    const signals = useMemo(
        () =>
            new Map(
                (tradingSignals ?? []).map((signal) => [
                    signal.instrumentId,
                    signal,
                ])
            ),
        [tradingSignals]
    )

    if (instruments === undefined || signalsPending) {
        return <PageSpinner />
    }

    const filteredInstruments = appliedQuery
        ? instruments.filter(
              ({ name, code }) =>
                  name.toLowerCase().includes(appliedQuery) ||
                  code.toLowerCase().includes(appliedQuery)
          )
        : instruments

    return (
        <div>
            <div className="page-header">
                <h2>Instruments</h2>
                {searchEnabled && (
                    <input
                        type="search"
                        className="input"
                        aria-label="Search instruments"
                        placeholder="Search by name or ticker"
                        value={query}
                        onChange={(event) => updateQuery(event.target.value)}
                    />
                )}
            </div>
            <InstrumentsGrid
                instruments={filteredInstruments}
                signals={signals}
            />
        </div>
    )
}
