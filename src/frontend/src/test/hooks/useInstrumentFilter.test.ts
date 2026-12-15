import { act, renderHook } from "@testing-library/react"
import { useInstrumentFilter } from "../../hooks/useInstrumentFilter"

function advanceTime(ms: number) {
    act(() => {
        vi.advanceTimersByTime(ms)
    })
}

describe("useInstrumentFilter", () => {
    beforeEach(() => {
        vi.useFakeTimers()
    })

    afterEach(() => {
        vi.useRealTimers()
    })

    test("applies each qualifying keystroke after its own 300 ms delay", () => {
        const { result } = renderHook(() => useInstrumentFilter(true, 1, 300))

        act(() => result.current.updateQuery("A"))
        expect(result.current.isPending).toBe(true)
        advanceTime(100)
        act(() => result.current.updateQuery("AB"))
        advanceTime(199)
        expect(result.current.appliedQuery).toBe("")

        advanceTime(1)
        expect(result.current.appliedQuery).toBe("a")
        expect(result.current.isPending).toBe(true)

        advanceTime(99)
        expect(result.current.appliedQuery).toBe("a")

        advanceTime(1)
        expect(result.current.appliedQuery).toBe("ab")
        expect(result.current.isPending).toBe(false)
    })

    test("clearing restores the full list immediately and cancels pending filters", () => {
        const { result } = renderHook(() => useInstrumentFilter(true, 1, 300))

        act(() => result.current.updateQuery("A"))
        advanceTime(300)
        act(() => result.current.updateQuery("AB"))
        act(() => result.current.updateQuery(""))
        expect(result.current.appliedQuery).toBe("")
        expect(result.current.isPending).toBe(false)

        advanceTime(300)
        expect(result.current.appliedQuery).toBe("")
    })

    test("only applies input at or above the trimmed minimum length", () => {
        const { result } = renderHook(() => useInstrumentFilter(true, 3, 200))

        act(() => result.current.updateQuery(" A "))
        advanceTime(200)
        act(() => result.current.updateQuery(" AB "))
        advanceTime(200)
        expect(result.current.appliedQuery).toBe("")

        act(() => result.current.updateQuery(" ABC "))
        advanceTime(199)
        expect(result.current.appliedQuery).toBe("")
        advanceTime(1)
        expect(result.current.appliedQuery).toBe("abc")

        act(() => result.current.updateQuery("AB"))
        expect(result.current.appliedQuery).toBe("")
    })

    test("a delay change discards pending filters and reschedules the latest input", () => {
        const { result, rerender } = renderHook(
            ({ delay }) => useInstrumentFilter(true, 1, delay),
            { initialProps: { delay: 300 } }
        )

        act(() => result.current.updateQuery("B"))
        advanceTime(100)
        act(() => result.current.updateQuery("Bl"))
        advanceTime(50)
        rerender({ delay: 500 })
        advanceTime(499)
        expect(result.current.appliedQuery).toBe("")

        advanceTime(1)
        expect(result.current.appliedQuery).toBe("bl")
    })
})
