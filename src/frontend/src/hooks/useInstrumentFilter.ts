import { useCallback, useEffect, useRef, useState } from "react"

export function useInstrumentFilter(
    enabled: boolean,
    minChars: number,
    delayMs: number
) {
    const [query, setQuery] = useState("")
    const [appliedQuery, setAppliedQuery] = useState("")
    const latestQuery = useRef("")
    const pendingTimers = useRef(new Set<number>())

    const cancelPending = useCallback(() => {
        for (const timer of pendingTimers.current) {
            window.clearTimeout(timer)
        }
        pendingTimers.current.clear()
    }, [])

    const apply = useCallback(
        (value: string) => {
            const trimmed = value.trim()
            if (!enabled || !trimmed || trimmed.length < minChars) {
                cancelPending()
                setAppliedQuery("")
                return
            }

            const normalized = trimmed.toLowerCase()
            if (delayMs === 0) {
                setAppliedQuery(normalized)
                return
            }

            // Each qualifying keystroke gets its own fixed delay, rather than debouncing.
            const timer = window.setTimeout(() => {
                pendingTimers.current.delete(timer)
                setAppliedQuery(normalized)
            }, delayMs)
            pendingTimers.current.add(timer)
        },
        [cancelPending, delayMs, enabled, minChars]
    )

    const updateQuery = (value: string) => {
        latestQuery.current = value
        setQuery(value)
        apply(value)
    }

    useEffect(() => {
        if (!enabled) {
            latestQuery.current = ""
            setQuery("")
        }
        apply(latestQuery.current)
        return cancelPending
    }, [apply, cancelPending, enabled])

    return { query, updateQuery, appliedQuery: enabled ? appliedQuery : "" }
}
