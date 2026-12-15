import "@testing-library/jest-dom/vitest"
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { MemoryRouter } from "react-router"
import { FormatterWrapper, UserContextWrapper } from "../providers"
import InstrumentsPage from "../../pages/protected/Instruments"
import { getInstrumentSearchSettings } from "../../api/featureFlags"
import { Instrument } from "../../api/instrument"
import { getTradingSignals, TradingSignal } from "../../api/signal"
import { instrumentKeys, userKeys } from "../../utils/queryKeys"
import { FakeEventSource } from "../fakeEventSource"

vi.mock("../../api/signal", () => ({ getTradingSignals: vi.fn() }))
vi.mock(import("../../api/featureFlags"), async (importOriginal) => ({
    ...(await importOriginal()),
    getInstrumentSearchSettings: vi.fn(),
}))

const TEST_USER_ID = "1"

const instrument: Instrument = {
    id: "a",
    code: "AAA",
    name: "AAA Inc",
    description: "AAA Incorporated",
    productId: 1,
    productName: "Share",
    amount: 0,
    price: {
        timestamp: "2026-12-03T10:00:00Z",
        open: 10,
        high: 11,
        low: 9,
        close: 10.5,
    },
}

const secondInstrument: Instrument = {
    ...instrument,
    id: "b",
    code: "BBB",
    name: "Blue Sky",
    description: "Blue Sky Incorporated",
}

const searchEnabled = { enabled: true, minChars: 1, delayMs: 0 }

function renderPage() {
    const client = new QueryClient()
    client.setQueryData(userKeys.byId(TEST_USER_ID), {
        id: TEST_USER_ID,
        firstName: "First",
        lastName: "Last",
        email: "test@email.com",
        packageType: "1",
        address: "test address 123",
    })
    client.setQueryData(instrumentKeys.byUser(TEST_USER_ID), [
        instrument,
        secondInstrument,
    ])
    return render(
        <QueryClientProvider client={client}>
            <UserContextWrapper>
                <MemoryRouter>
                    <FormatterWrapper>
                        <InstrumentsPage />
                    </FormatterWrapper>
                </MemoryRouter>
            </UserContextWrapper>
        </QueryClientProvider>
    )
}

describe("InstrumentsPage", () => {
    beforeEach(() => {
        vi.mocked(getInstrumentSearchSettings).mockResolvedValue({
            enabled: false,
            minChars: 1,
            delayMs: 300,
        })
    })

    afterEach(() => {
        vi.mocked(getTradingSignals).mockReset()
        vi.mocked(getInstrumentSearchSettings).mockReset()
    })

    test("waits for the trading signals before showing the instruments", () => {
        vi.mocked(getTradingSignals).mockReturnValue(new Promise(() => {}))

        const { container } = renderPage()

        expect(container.querySelector(".page-spinner")).toBeInTheDocument()
        expect(screen.queryByText("AAA")).not.toBeInTheDocument()
    })

    test("shows the instruments with their signals once loaded", async () => {
        const signal: TradingSignal = {
            instrumentId: "a",
            signal: "buy",
            hitRate: 0.47,
        }
        vi.mocked(getTradingSignals).mockResolvedValue([signal])

        renderPage()

        expect(await screen.findByText("Buy")).toBeInTheDocument()
    })

    test("shows the instruments without signals when the signals fail", async () => {
        vi.spyOn(console, "error").mockImplementation(() => {})
        vi.mocked(getTradingSignals).mockRejectedValue(new Error("boom"))

        renderPage()

        expect(await screen.findByText("Instruments")).toBeInTheDocument()
        expect(screen.queryByText("Buy")).not.toBeInTheDocument()
    })

    describe("when a flag changes in Feature Management", () => {
        beforeEach(() => {
            FakeEventSource.reset()
            vi.stubGlobal("EventSource", FakeEventSource)
        })

        afterEach(() => {
            vi.unstubAllGlobals()
        })

        test("reloads the signals when trading_signals changes", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockResolvedValueOnce([buySignal])
            renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged(["trading_signals"]))

            expect(await screen.findByText("Buy")).toBeInTheDocument()
        })

        test("shows the spinner while the signals reload", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockReturnValueOnce(new Promise(() => {}))
            const { container } = renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged(["trading_signals"]))

            await waitFor(() =>
                expect(
                    container.querySelector(".page-spinner")
                ).toBeInTheDocument()
            )
        })

        test("refreshes the signals when it's unclear which flag changed", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockResolvedValueOnce([buySignal])
            renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged([]))

            expect(await screen.findByText("Buy")).toBeInTheDocument()
        })

        test("keeps showing the instruments while refreshing after an unclear change", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockReturnValueOnce(new Promise(() => {}))
            const { container } = renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged([]))
            await waitFor(() =>
                expect(getTradingSignals).toHaveBeenCalledTimes(2)
            )

            expect(
                container.querySelector(".page-spinner")
            ).not.toBeInTheDocument()
        })

        test("ignores changes to other flags", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged(["high_cpu_usage"]))

            expect(getTradingSignals).toHaveBeenCalledTimes(1)
        })

        test("enables and disables search live without opening another stream", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            renderPage()
            await screen.findByText("Instruments")
            expect(screen.queryByRole("searchbox")).not.toBeInTheDocument()

            vi.mocked(getInstrumentSearchSettings).mockResolvedValue(
                searchEnabled
            )
            act(() => flagsChanged(["instrument_search_enabled"]))
            const search = await screen.findByRole("searchbox", {
                name: "Search instruments",
            })
            expect(FakeEventSource.instances).toHaveLength(1)

            fireEvent.change(search, { target: { value: " lUe " } })
            expect(screen.getByText("BBB")).toBeInTheDocument()
            expect(screen.queryByText("AAA")).not.toBeInTheDocument()

            fireEvent.change(search, { target: { value: "aa" } })
            expect(screen.getByText("AAA")).toBeInTheDocument()
            expect(screen.queryByText("BBB")).not.toBeInTheDocument()

            vi.mocked(getInstrumentSearchSettings).mockResolvedValue({
                ...searchEnabled,
                enabled: false,
            })
            act(() => flagsChanged(["instrument_search_enabled"]))
            await screen.findByText("BBB")
            expect(screen.queryByRole("searchbox")).not.toBeInTheDocument()

            vi.mocked(getInstrumentSearchSettings).mockResolvedValue(
                searchEnabled
            )
            act(() => flagsChanged(["instrument_search_enabled"]))
            expect(await screen.findByRole("searchbox")).toHaveValue("")
        })

        test("reapplies the retained input when the minimum changes live", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            vi.mocked(getInstrumentSearchSettings).mockResolvedValue({
                ...searchEnabled,
                minChars: 3,
            })
            renderPage()
            const search = await screen.findByRole("searchbox")
            fireEvent.change(search, { target: { value: "bb" } })
            expect(screen.getByText("AAA")).toBeInTheDocument()

            vi.mocked(getInstrumentSearchSettings).mockResolvedValue(
                searchEnabled
            )
            act(() => flagsChanged(["instrument_search_min_chars"]))

            await waitFor(() =>
                expect(screen.queryByText("AAA")).not.toBeInTheDocument()
            )
            expect(search).toHaveValue("bb")
            expect(screen.getByText("BBB")).toBeInTheDocument()
        })

        test("hides search without blocking the grid if refreshing settings fails", async () => {
            vi.spyOn(console, "error").mockImplementation(() => {})
            vi.mocked(getTradingSignals).mockResolvedValue([])
            vi.mocked(getInstrumentSearchSettings).mockResolvedValue(
                searchEnabled
            )
            renderPage()
            const search = await screen.findByRole("searchbox")
            fireEvent.change(search, { target: { value: "bb" } })

            vi.mocked(getInstrumentSearchSettings).mockRejectedValue(
                new Error("settings unavailable")
            )
            act(() => flagsChanged([]))

            await screen.findByText("AAA")
            expect(screen.queryByRole("searchbox")).not.toBeInTheDocument()
        })

        test("closes the stream when leaving the page", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            const { unmount } = renderPage()
            await screen.findByText("Instruments")

            unmount()

            expect(FakeEventSource.instances[0].closed).toBe(true)
        })
    })
})

const buySignal: TradingSignal = {
    instrumentId: "a",
    signal: "buy",
    hitRate: 0.47,
}

function flagsChanged(flags: string[]) {
    FakeEventSource.instances[0].emit(
        "flags-changed",
        JSON.stringify({ flags })
    )
}
