import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createTestQueryClient, queryWrapper } from "@/lib/lib.query-test";
import { healthKeys } from "./health.queries";
import { useApiHealth } from "./health.use-api";

const BASE = "http://localhost:5080";
const healthy = { status: "Healthy", checks: { api: { status: "Healthy" }, postgres: { status: "Healthy" }, redis: { status: "Healthy" } } };

function respond(status: number, body: unknown) {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("useApiHealth", () => {
  it("is checking until the first answer, then returns the report", async () => {
    const fetchMock = vi.fn(async () => respond(200, healthy));
    vi.stubGlobal("fetch", fetchMock);
    const { result } = renderHook(() => useApiHealth(BASE), { wrapper: queryWrapper() });

    expect(result.current).toMatchObject({ result: null, checking: true, checkedAt: null });
    await waitFor(() => expect(result.current.checking).toBe(false));
    expect(result.current.result).toEqual({ kind: "report", report: healthy, httpStatus: 200 });
    expect(result.current.checkedAt).toBeInstanceOf(Date);
    expect(fetchMock).toHaveBeenCalledWith(`${BASE}/health`, expect.objectContaining({ method: "GET" }));
  });

  it("keeps a 503 health body as data, not as the API being down", async () => {
    const down = { status: "Unhealthy", checks: { api: { status: "Healthy" }, redis: { status: "Unhealthy" } } };
    vi.stubGlobal("fetch", vi.fn(async () => respond(503, down)));
    const { result } = renderHook(() => useApiHealth(BASE), { wrapper: queryWrapper() });

    await waitFor(() => expect(result.current.result).toEqual({ kind: "report", report: down, httpStatus: 503 }));
  });

  it("reports the API as unreachable when the request fails", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => Promise.reject(new TypeError("Failed to fetch"))));
    const { result } = renderHook(() => useApiHealth(BASE), { wrapper: queryWrapper() });

    await waitFor(() => expect(result.current.result).toEqual({ kind: "unreachable", reason: "network" }));
  });

  it("checks again on refresh and keeps the last answer while it does", async () => {
    let answerSecondCheck = () => {};
    const fetchMock = vi
      .fn()
      .mockImplementationOnce(async () => respond(200, healthy))
      .mockImplementationOnce(() => new Promise<Response>((resolve) => (answerSecondCheck = () => resolve(respond(200, healthy)))));
    vi.stubGlobal("fetch", fetchMock);
    const { result } = renderHook(() => useApiHealth(BASE), { wrapper: queryWrapper() });
    await waitFor(() => expect(result.current.checking).toBe(false));
    const firstRefresh = result.current.refresh;

    act(() => result.current.refresh());
    await waitFor(() => expect(result.current.checking).toBe(true));
    expect(result.current.result?.kind).toBe("report");
    act(() => answerSecondCheck());
    await waitFor(() => expect(result.current.checking).toBe(false));
    expect(fetchMock).toHaveBeenCalledTimes(2);
    // refresh keeps the same identity, so components that receive it don't re-render for nothing.
    expect(result.current.refresh).toBe(firstRefresh);
  });

  it("stores the answer under the shared health key", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => respond(200, healthy)));
    const client = createTestQueryClient();
    const { result } = renderHook(() => useApiHealth(BASE), { wrapper: queryWrapper(client) });
    await waitFor(() => expect(result.current.checking).toBe(false));

    expect(client.getQueryData(healthKeys.status(BASE))).toEqual({ kind: "report", report: healthy, httpStatus: 200 });
  });
});
