import { describe, expect, it, vi } from "vitest";
import { fetchHealth, parseHealthReport } from "./health.fetch";

const BASE = "http://localhost:5080";

function jsonResponse(status: number, body: unknown, contentType = "application/json"): Response {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": contentType } });
}

describe("parseHealthReport", () => {
  it("accepts the API's report shape", () => {
    expect(parseHealthReport({ status: "Healthy", checks: { api: { status: "Healthy" } } })).toEqual({
      status: "Healthy",
      checks: { api: { status: "Healthy" } },
    });
  });

  it("rejects unknown statuses and malformed checks", () => {
    expect(parseHealthReport({ status: "Fine", checks: {} })).toBeNull();
    expect(parseHealthReport({ status: "Healthy", checks: { api: { status: "Up" } } })).toBeNull();
    expect(parseHealthReport({ status: "Healthy" })).toBeNull();
    expect(parseHealthReport(null)).toBeNull();
  });
});

describe("fetchHealth", () => {
  it("calls /health on the API base URL without credentials", async () => {
    const fetchImpl = vi.fn<typeof fetch>().mockResolvedValue(jsonResponse(200, { status: "Healthy", checks: {} }));
    await fetchHealth(BASE, { fetchImpl });
    const [url, init] = fetchImpl.mock.calls[0]!;
    expect(url).toBe(`${BASE}/health`);
    expect(init).toMatchObject({ method: "GET", credentials: "omit", cache: "no-store" });
  });

  it("returns a healthy report on 200", async () => {
    const body = { status: "Healthy", checks: { api: { status: "Healthy" }, postgres: { status: "Healthy" }, redis: { status: "Healthy" } } };
    const result = await fetchHealth(BASE, { fetchImpl: async () => jsonResponse(200, body) });
    expect(result).toEqual({ kind: "report", report: body, httpStatus: 200 });
  });

  it("treats a 503 with a health body as a report, not as the API being down", async () => {
    const body = { status: "Unhealthy", checks: { api: { status: "Healthy" }, postgres: { status: "Healthy" }, redis: { status: "Unhealthy" } } };
    const result = await fetchHealth(BASE, { fetchImpl: async () => jsonResponse(503, body) });
    expect(result).toEqual({ kind: "report", report: body, httpStatus: 503 });
  });

  it("reports Problem Details errors with their correlation ID", async () => {
    const problem = { title: "Internal Server Error", status: 500, correlationId: "abc-123" };
    const result = await fetchHealth(BASE, { fetchImpl: async () => jsonResponse(500, problem, "application/problem+json") });
    expect(result).toEqual({ kind: "error", httpStatus: 500, message: "Internal Server Error", correlationId: "abc-123" });
  });

  it("reports a body that is not a health report as an error", async () => {
    const result = await fetchHealth(BASE, {
      fetchImpl: async () => new Response("<html>proxy error</html>", { status: 200, headers: { "Content-Type": "text/html" } }),
    });
    expect(result).toMatchObject({ kind: "error", httpStatus: 200 });
  });

  it("reports a network failure as unreachable", async () => {
    const result = await fetchHealth(BASE, {
      fetchImpl: async () => {
        throw new TypeError("Failed to fetch");
      },
    });
    expect(result).toEqual({ kind: "unreachable", reason: "network" });
  });

  it("gives up after the timeout and reports it", async () => {
    vi.useFakeTimers();
    try {
      const hanging: typeof fetch = (_url, init) =>
        new Promise((_resolve, reject) => {
          init?.signal?.addEventListener("abort", () => reject(new DOMException("Aborted", "AbortError")));
        });
      const pending = fetchHealth(BASE, { fetchImpl: hanging, timeoutMs: 8000 });
      await vi.advanceTimersByTimeAsync(8000);
      await expect(pending).resolves.toEqual({ kind: "unreachable", reason: "timeout" });
    } finally {
      vi.useRealTimers();
    }
  });

  it("rethrows when the caller aborts, so stale checks are dropped", async () => {
    const controller = new AbortController();
    const hanging: typeof fetch = (_url, init) =>
      new Promise((_resolve, reject) => {
        init?.signal?.addEventListener("abort", () => reject(new DOMException("Aborted", "AbortError")));
      });
    const pending = fetchHealth(BASE, { fetchImpl: hanging, signal: controller.signal });
    controller.abort();
    await expect(pending).rejects.toThrow();
  });
});
